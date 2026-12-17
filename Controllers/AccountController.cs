using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using EMP.Data;
using EMP.Models;
using EMP.Services;

namespace EMP.Controllers;

public class AccountController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ITenantService _tenantService;

    public AccountController(ApplicationDbContext context, ITenantService tenantService)
    {
        _context = context;
        _tenantService = tenantService;
    }

    [HttpGet]
    public async Task<IActionResult> Register()
    {
        ViewBag.Groups = await _context.CustomerGroups.ToListAsync();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        // Honeypot bot trap check: if WebsiteUrl is filled, silently ignore and pretend success
        if (!string.IsNullOrWhiteSpace(model.WebsiteUrl))
        {
            TempData["SuccessMessage"] = "Kayıt başvurunuz başarıyla alındı. B2B portalımız güvenlik ve yetkilendirme amacıyla yönetici onayı ile çalışmaktadır. Başvurunuz incelendikten sonra tarafınıza bilgi verilecek ve girişiniz aktif edilecektir.";
            return RedirectToAction("Login");
        }

        if (ModelState.IsValid)
        {
            if (await _context.AuthUsers.AnyAsync(u => u.Email == model.Email))
            {
                ModelState.AddModelError("", "Bu e-posta adresi zaten kullanılıyor.");
                ViewBag.Groups = await _context.CustomerGroups.ToListAsync();
                return View(model);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var customer = new Customer
                {
                    CompanyName = model.CompanyName,
                    GroupId = model.GroupId, 
                    IsActive = false, // B2B Admin onayı bekliyor
                    CreatedAt = DateTime.Now,
                    CurrentBalance = 0
                };
                _context.Customers.Add(customer);
                await _context.SaveChangesAsync();

                var account = new CustomerAccount
                {
                    CustomerId = customer.CustomerId,
                    Currency = "TRY",
                    CurrentBalance = 0,
                    CreditLimit = 0,
                    LastUpdated = DateTime.Now
                };
                _context.CustomerAccounts.Add(account);
                await _context.SaveChangesAsync();
                
                var authUser = new AuthUser
                {
                    UserName = model.Email,
                    NormalizedUserName = model.Email.ToUpper(),
                    Email = model.Email,
                    NormalizedEmail = model.Email.ToUpper(),
                    EmailConfirmed = false,
                    SecurityStamp = Guid.NewGuid().ToString(),
                    ConcurrencyStamp = Guid.NewGuid().ToString(),
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password)
                };

                var customerRole = await _context.AuthRoles.FirstOrDefaultAsync(r => r.RoleName == "Customer");
                if (customerRole != null)
                {
                    authUser.Roles.Add(customerRole);
                }

                _context.AuthUsers.Add(authUser);
                await _context.SaveChangesAsync();

                var verifyToken = Guid.NewGuid().ToString();
                _context.AuthUserTokens.Add(new AuthUserToken
                {
                    UserId = authUser.Id,
                    LoginProvider = "Local",
                    Name = "EmailVerificationToken",
                    Value = verifyToken
                });
                await _context.SaveChangesAsync();

                var userProfile = new User
                {
                    FirstName = model.FirstName,
                    LastName = model.LastName,
                    Email = model.Email,
                    IdentityUserId = authUser.Id,
                    CustomerId = customer.CustomerId,
                    Role = "Customer",
                    CreatedAt = DateTime.Now
                };
                _context.Users.Add(userProfile);
                await _context.SaveChangesAsync();

                // 5. Adres Oluştur (Eğer adres bilgisi girilmişse)
                if (!string.IsNullOrEmpty(model.AddressLine1))
                {
                    var address = new Address
                    {
                        CustomerId = customer.CustomerId,
                        AddressName = model.AddressName ?? "Merkez Adres",
                        AddressType = "both",
                        FullName = $"{model.FirstName} {model.LastName}",
                        CellPhone = model.CellPhone,
                        AddressLine1 = model.AddressLine1,
                        City = model.City,
                        District = model.District,
                        PostalCode = model.PostalCode,
                        IsDefault = true,
                        IsDeleted = false
                    };
                    _context.Addresses.Add(address);
                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();

                TempData["SuccessMessage"] = "Kayıt başvurunuz başarıyla alındı. B2B portalımız güvenlik ve yetkilendirme amacıyla yönetici onayı ile çalışmaktadır. Başvurunuz incelendikten sonra tarafınıza bilgi verilecek ve girişiniz aktif edilecektir.";
                return RedirectToAction("Login");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Kayıt sırasında bir hata oluştu: " + ex.Message);
            }
        }

        ViewBag.Groups = await _context.CustomerGroups.ToListAsync();
        return View(model);
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        
        var model = new LoginViewModel();
        if (Request.Cookies.TryGetValue("SavedTenantCode", out var savedTenant))
        {
            model.TenantCode = savedTenant;
            model.RememberMe = true;
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (ModelState.IsValid)
        {
            var tenant = _tenantService.GetTenantById(model.TenantCode);
            if (tenant == null)
            {
                ModelState.AddModelError(string.Empty, "Geçersiz firma kodu.");
                return View(model);
            }

            // Bind connection context to this tenant schema for authentication query
            _tenantService.SetCurrentTenant(tenant);

            var user = await _context.AuthUsers
                .Include(u => u.Roles)
                .FirstOrDefaultAsync(u => u.UserName == model.UserName);

            if (user != null)
            {
                if (user.LockoutEnabled && user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.UtcNow)
                {
                    ModelState.AddModelError(string.Empty, $"Hesabınız kilitlenmiştir. Açılış: {user.LockoutEnd.Value.LocalDateTime}");
                    return View(model);
                }

                if (!string.IsNullOrEmpty(user.PasswordHash) && BCrypt.Net.BCrypt.Verify(model.Password, user.PasswordHash))
                {
                    if (!user.EmailConfirmed)
                    {
                        ModelState.AddModelError("", "E-posta adresinizi doğrulamanız gerekmektedir.");
                        return View(model);
                    }

                    user.AccessFailedCount = 0;
                    user.LockoutEnd = null;
                    await _context.SaveChangesAsync();

                    // Check if the user has a profile in the active tenant's schema
                    var profile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == user.Id);
                    bool isSuperAdmin = user.Roles.Any(r => r.RoleName == "SuperAdmin");

                    if (profile == null && !isSuperAdmin)
                    {
                        ModelState.AddModelError("", "Bu firmaya erişim izniniz bulunmamaktadır.");
                        return View(model);
                    }

                    // B2B Admin Onay Kontrolü
                    if (profile?.CustomerId != null && !isSuperAdmin)
                    {
                        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.CustomerId == profile.CustomerId);
                        if (customer != null && customer.IsActive == false)
                        {
                            ModelState.AddModelError("", "Hesabınız henüz yönetici onayından geçmemiştir. Başvurunuz incelendikten sonra tarafınıza bilgi verilecek ve girişiniz aktif edilecektir.");
                            return View(model);
                        }
                    }

                    var claims = new List<Claim>
                    {
                        new Claim(ClaimTypes.Name, user.UserName ?? ""),
                        new Claim(ClaimTypes.Email, user.Email ?? ""),
                        new Claim("UserId", user.Id.ToString()),
                        new Claim("SecurityStamp", user.SecurityStamp ?? ""),
                        new Claim("TenantId", tenant.TenantId)
                    };

                    if (profile?.CustomerId != null)
                    {
                        claims.Add(new Claim("CustomerId", profile.CustomerId.ToString()));
                    }

                    // Add tenant-specific role claim
                    if (profile != null && !string.IsNullOrEmpty(profile.Role))
                    {
                        claims.Add(new Claim(ClaimTypes.Role, profile.Role));
                    }
                    else if (profile != null && profile.CustomerId.HasValue)
                    {
                        claims.Add(new Claim(ClaimTypes.Role, "Customer"));
                    }

                    // Add global roles (avoid duplicates)
                    foreach (var role in user.Roles)
                    {
                        if (!string.IsNullOrEmpty(role.RoleName))
                        {
                            if (!claims.Any(c => c.Type == ClaimTypes.Role && c.Value == role.RoleName))
                            {
                                claims.Add(new Claim(ClaimTypes.Role, role.RoleName));
                            }
                        }
                    }

                    var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                    var authProperties = new AuthenticationProperties
                    {
                        IsPersistent = model.RememberMe,
                        ExpiresUtc = model.RememberMe 
                            ? DateTimeOffset.UtcNow.AddDays(30) 
                            : DateTimeOffset.UtcNow.AddHours(8)
                    };

                    if (model.RememberMe)
                    {
                        var cookieOptions = new CookieOptions
                        {
                            Expires = DateTimeOffset.UtcNow.AddDays(30),
                            HttpOnly = true,
                            Secure = Request.IsHttps,
                            SameSite = SameSiteMode.Lax
                        };
                        Response.Cookies.Append("SavedTenantCode", model.TenantCode, cookieOptions);
                    }
                    else
                    {
                        Response.Cookies.Delete("SavedTenantCode");
                    }

                    await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(claimsIdentity), authProperties);

                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
                    
                    return RedirectToAction("Index", "Home");
                }
                
                if (user.LockoutEnabled)
                {
                    user.AccessFailedCount++;
                    if (user.AccessFailedCount >= 5) user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(15);
                    await _context.SaveChangesAsync();
                }
            }

            ModelState.AddModelError(string.Empty, "Geçersiz kullanıcı adı veya şifre.");
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult ForgotPassword() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (ModelState.IsValid)
        {
            var user = await _context.AuthUsers.FirstOrDefaultAsync(u => u.Email == model.Email);
            if (user != null)
            {
                var token = Guid.NewGuid().ToString();
                var expiry = DateTime.UtcNow.AddHours(2).Ticks;
                
                var oldTokens = _context.AuthUserTokens.Where(t => t.UserId == user.Id && t.Name == "ResetPasswordToken");
                _context.AuthUserTokens.RemoveRange(oldTokens);

                _context.AuthUserTokens.Add(new AuthUserToken
                {
                    UserId = user.Id,
                    LoginProvider = "Local",
                    Name = "ResetPasswordToken",
                    Value = $"{token}|{expiry}"
                });
                await _context.SaveChangesAsync();
            }
            TempData["SuccessMessage"] = "Şifre sıfırlama bağlantısı gönderildi.";
            return View();
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(string token, string email)
    {
        var user = await _context.AuthUsers.Include(u => u.AuthUserTokens).FirstOrDefaultAsync(u => u.Email == email);
        if (user == null) return RedirectToAction("Login");

        var tokenRecord = user.AuthUserTokens.FirstOrDefault(t => t.Name == "ResetPasswordToken");
        if (tokenRecord == null) return RedirectToAction("Login");

        var parts = tokenRecord.Value?.Split('|');
        if (parts == null || parts.Length < 2 || parts[0] != token) return RedirectToAction("Login");

        if (new DateTime(long.Parse(parts[1])) < DateTime.UtcNow) return View("ForgotPassword");

        return View(new ResetPasswordViewModel { Token = token, Email = email });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (ModelState.IsValid)
        {
            var user = await _context.AuthUsers.Include(u => u.AuthUserTokens).FirstOrDefaultAsync(u => u.Email == model.Email);
            if (user != null)
            {
                var tokenRecord = user.AuthUserTokens.FirstOrDefault(t => t.Name == "ResetPasswordToken" && t.Value.StartsWith(model.Token));
                if (tokenRecord != null)
                {
                    user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.NewPassword);
                    user.SecurityStamp = Guid.NewGuid().ToString();
                    _context.AuthUserTokens.Remove(tokenRecord);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Şifreniz güncellendi.";
                    return RedirectToAction("Login");
                }
            }
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(int userId, string token)
    {
        var user = await _context.AuthUsers.Include(u => u.AuthUserTokens).FirstOrDefaultAsync(u => u.Id == userId);
        if (user != null)
        {
            var tokenRecord = user.AuthUserTokens.FirstOrDefault(t => t.Name == "EmailVerificationToken" && t.Value == token);
            if (tokenRecord != null)
            {
                user.EmailConfirmed = true;
                _context.AuthUserTokens.Remove(tokenRecord);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "E-posta doğrulandı.";
                return RedirectToAction("Login");
            }
        }
        return BadRequest();
    }

    [AllowAnonymous]
    [AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        try { HttpContext.Session?.Clear(); } catch { }
        Response.Cookies.Delete(".AspNetCore.Cookies", new CookieOptions
        {
            Path = "/",
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax
        });
        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Expires"] = "0";
        return RedirectToAction("Login", "Account");
    }

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<IActionResult> Profile()
    {
        var email = User.Identity?.Name;
        var authUser = await _context.AuthUsers.FirstOrDefaultAsync(u => u.UserName == email);
        if (authUser == null) return NotFound();

        // Profil verisini (User tablosu) ve şirketini (Customer) direkt çekiyoruz
        var profile = await _context.Users
            .Include(u => u.Customer)
            .FirstOrDefaultAsync(u => u.IdentityUserId == authUser.Id);

        var model = new UserProfileViewModel
        {
            FirstName = profile?.FirstName ?? "",
            LastName = profile?.LastName ?? "",
            Email = authUser.Email ?? "",
            PhoneNumber = authUser.PhoneNumber,
            CompanyName = profile?.Customer?.CompanyName
        };

        return View(model);
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(UserProfileViewModel model)
    {
        if (ModelState.IsValid)
        {
            var email = User.Identity?.Name;
            var user = await _context.AuthUsers.Include(u => u.Users).FirstOrDefaultAsync(u => u.UserName == email);
            if (user != null)
            {
                user.PhoneNumber = model.PhoneNumber;
                var profile = user.Users.FirstOrDefault();
                if (profile != null) { profile.FirstName = model.FirstName; profile.LastName = model.LastName; }
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Profil güncellendi.";
                return RedirectToAction("Profile");
            }
        }
        return View(model);
    }

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public IActionResult ChangePassword() => View();

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (ModelState.IsValid)
        {
            var user = await _context.AuthUsers.FirstOrDefaultAsync(u => u.UserName == User.Identity.Name);
            if (user != null && BCrypt.Net.BCrypt.Verify(model.OldPassword, user.PasswordHash))
            {
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.NewPassword);
                user.SecurityStamp = Guid.NewGuid().ToString();
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Şifre değiştirildi.";
                return RedirectToAction("Profile");
            }
            ModelState.AddModelError("", "Mevcut şifre hatalı.");
        }
        return View(model);
    }

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<IActionResult> Orders(string? status, string? search)
    {
        var userIdStr = User.FindFirst("UserId")?.Value;
        if (!int.TryParse(userIdStr, out int userId)) return RedirectToAction("Login");

        var userProfile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == userId);
        if (userProfile == null) return RedirectToAction("Login");

        var query = _context.Orders
            .Include(o => o.OrderItems).ThenInclude(i => i.Product)
            .Include(o => o.Shipments)
            .Include(o => o.Payments)
            .Include(o => o.Invoices)
            .Where(o => o.UserId == userProfile.UserId)
            .AsQueryable();

        // Status filter
        if (!string.IsNullOrEmpty(status))
        {
            query = query.Where(o => o.Status == status);
        }

        // Search by Order ID or Notes
        if (!string.IsNullOrEmpty(search))
        {
            search = search.Trim();
            if (int.TryParse(search.Replace("#", ""), out int searchOrderId))
            {
                query = query.Where(o => o.OrderId == searchOrderId || (o.Notes != null && o.Notes.Contains(search)));
            }
            else
            {
                query = query.Where(o => (o.Notes != null && o.Notes.Contains(search)) ||
                                         o.OrderItems.Any(i => i.Product != null && i.Product.ProductName.Contains(search)));
            }
        }

        var allUserOrders = await _context.Orders
            .Where(o => o.UserId == userProfile.UserId)
            .ToListAsync();

        // Customer Stats
        ViewBag.TotalOrdersCount = allUserOrders.Count;
        ViewBag.ActiveOrdersCount = allUserOrders.Count(o => o.Status == "Pending" || o.Status == "Confirmed" || o.Status == "Shipped");
        ViewBag.DeliveredOrdersCount = allUserOrders.Count(o => o.Status == "Delivered");
        ViewBag.TotalSpentAmount = allUserOrders.Where(o => o.Status != "Cancelled").Sum(o => o.TotalAmount);
        ViewBag.StatusCounts = allUserOrders.GroupBy(o => o.Status ?? "").ToDictionary(g => g.Key, g => g.Count());
        ViewBag.CurrentStatusFilter = status ?? "";
        ViewBag.CurrentSearch = search ?? "";

        var orders = await query.OrderByDescending(o => o.OrderDate).ToListAsync();
        return View(orders);
    }

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<IActionResult> OrderDetail(int id)
    {
        var userIdStr = User.FindFirst("UserId")?.Value;
        if (!int.TryParse(userIdStr, out int userId)) return RedirectToAction("Login");

        var userProfile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == userId);
        if (userProfile == null) return NotFound();

        var order = await _context.Orders
            .Include(o => o.OrderItems).ThenInclude(i => i.Product)
            .Include(o => o.BillingAddress).Include(o => o.ShippingAddress)
            .Include(o => o.Payments).Include(o => o.Shipments)
            .FirstOrDefaultAsync(o => o.OrderId == id && o.UserId == userProfile.UserId);

        if (order == null) return NotFound();

        return View(order);
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelOrder(int orderId, string? cancelReason)
    {
        var userIdStr = User.FindFirst("UserId")?.Value;
        if (!int.TryParse(userIdStr, out int userId)) return RedirectToAction("Login");

        var userProfile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == userId);
        if (userProfile == null) return NotFound();

        var order = await _context.Orders
            .Include(o => o.OrderItems)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.OrderId == orderId && o.UserId == userProfile.UserId);

        if (order == null) return NotFound();

        // Security check: Only 'Pending' orders can be cancelled by customers
        if (order.Status != "Pending")
        {
            TempData["Error"] = "İşleme alınmış veya kargoya verilmiş siparişler iptal edilemez. Lütfen müşteri temsilcinizle iletişime geçiniz.";
            return RedirectToAction(nameof(OrderDetail), new { id = orderId });
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // 1. Restore Stock for all items
            foreach (var item in order.OrderItems)
            {
                if (!string.IsNullOrEmpty(item.ProductKey))
                {
                    var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == item.ProductKey);
                    if (product != null)
                    {
                        int prevStock = product.QuantityInStock ?? 0;
                        int returnQty = item.Quantity ?? 0;
                        product.QuantityInStock = prevStock + returnQty;

                        _context.StockMovements.Add(new StockMovement
                        {
                            ProductKey = product.ProductKey,
                            MovementType = "giriş",
                            Quantity = returnQty,
                            UnitCost = item.UnitPrice,
                            PreviousStock = prevStock,
                            NewStock = product.QuantityInStock,
                            MovementDate = DateTime.Now,
                            RelatedOrderId = order.OrderId,
                            CustomerId = userProfile.CustomerId,
                            Notes = $"Müşteri Sipariş İptali İadesi #{order.OrderId}"
                        });
                    }
                }
            }

            // 2. Refund B2B Cari Account balance if applicable
            var cariPayment = order.Payments.FirstOrDefault(p => p.PaymentMethod == "cari");
            if (cariPayment != null && userProfile.CustomerId.HasValue)
            {
                var account = await _context.CustomerAccounts.FirstOrDefaultAsync(a => a.CustomerId == userProfile.CustomerId);
                if (account != null)
                {
                    account.CurrentBalance += order.TotalAmount; // Return debt
                    _context.AccountTransactions.Add(new AccountTransaction
                    {
                        AccountId = account.AccountId,
                        TransactionType = "alacak",
                        Amount = order.TotalAmount,
                        Description = $"Müşteri Sipariş İptali İadesi - Sipariş #{order.OrderId}",
                        TransactionDate = DateTime.Now,
                        PaymentId = cariPayment.PaymentId
                    });
                }
            }

            // 3. Mark payments as cancelled
            foreach (var payment in order.Payments)
            {
                payment.Status = "iptal";
            }

            // 4. Update order status
            order.Status = "Cancelled";
            if (!string.IsNullOrWhiteSpace(cancelReason))
            {
                order.Notes = (order.Notes != null ? order.Notes + " | " : "") + $"İptal Nedeni: {cancelReason.Trim()} ({DateTime.Now:dd.MM.yyyy HH:mm})";
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["Success"] = $"#{order.OrderId} numaralı siparişiniz başarıyla iptal edildi. Ürün stokları serbest bırakıldı.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Sipariş iptal edilirken bir hata oluştu: " + ex.Message;
        }

        return RedirectToAction(nameof(OrderDetail), new { id = orderId });
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reorder(int orderId)
    {
        var userIdStr = User.FindFirst("UserId")?.Value;
        if (!int.TryParse(userIdStr, out int userId)) return RedirectToAction("Login");

        var userProfile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == userId);
        if (userProfile == null) return NotFound();

        var order = await _context.Orders
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.OrderId == orderId && o.UserId == userProfile.UserId);

        if (order == null) return NotFound();

        // Get or create cart
        var cart = await _context.Carts
            .FirstOrDefaultAsync(c => c.UserId == userProfile.UserId && c.IsActive == true);

        if (cart == null)
        {
            cart = new Cart
            {
                UserId = userProfile.UserId,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                IsActive = true
            };
            _context.Carts.Add(cart);
            await _context.SaveChangesAsync();
        }

        int addedCount = 0;
        foreach (var item in order.OrderItems)
        {
            if (string.IsNullOrEmpty(item.ProductKey)) continue;

            var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductKey == item.ProductKey);
            if (product == null || (product.QuantityInStock ?? 0) <= 0) continue;

            int qtyToAdd = Math.Min(item.Quantity ?? 1, product.QuantityInStock ?? 1);

            var existing = await _context.CartItems.FirstOrDefaultAsync(c => c.CartId == cart.CartId && c.ProductKey == item.ProductKey);
            if (existing != null)
            {
                existing.Quantity = Math.Min((existing.Quantity ?? 0) + qtyToAdd, product.QuantityInStock ?? 1);
                existing.UpdatedAt = DateTime.Now;
            }
            else
            {
                _context.CartItems.Add(new CartItem
                {
                    CartId = cart.CartId,
                    ProductKey = item.ProductKey,
                    Quantity = qtyToAdd,
                    UnitPrice = item.UnitPrice,
                    TaxRate = item.TaxRate,
                    Currency = item.Currency ?? "TRY",
                    AddedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now,
                    ExchangeRate = 1
                });
            }
            addedCount++;
        }

        await _context.SaveChangesAsync();
        TempData["Success"] = addedCount > 0 
            ? $"Siparişteki {addedCount} kalem ürün sepetinize aktarıldı." 
            : "Siparişteki ürünler şu an stokta bulunmadığı için sepete eklenemedi.";

        return RedirectToAction("Index", "Cart");
    }

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<IActionResult> PrintOrder(int id)
    {
        var userIdStr = User.FindFirst("UserId")?.Value;
        if (!int.TryParse(userIdStr, out int userId)) return RedirectToAction("Login");

        var userProfile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == userId);
        if (userProfile == null) return NotFound();

        var order = await _context.Orders
            .Include(o => o.OrderItems).ThenInclude(i => i.Product)
            .Include(o => o.BillingAddress).Include(o => o.ShippingAddress)
            .Include(o => o.Payments).Include(o => o.Shipments)
            .Include(o => o.User).ThenInclude(u => u!.Customer)
            .FirstOrDefaultAsync(o => o.OrderId == id && o.UserId == userProfile.UserId);

        if (order == null) return NotFound();

        return View(order);
    }
}
