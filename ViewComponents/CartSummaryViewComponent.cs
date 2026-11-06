using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EMP.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Security.Claims;

namespace EMP.ViewComponents;

public class CartSummaryViewModel
{
    public int ItemCount { get; set; }
    public decimal TotalAmount { get; set; }
}

public class CartSummaryViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _context;

    public CartSummaryViewComponent(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var viewModel = new CartSummaryViewModel();

        if (User.Identity?.IsAuthenticated == true)
        {
            var userIdStr = ((ClaimsPrincipal)User).FindFirst("UserId")?.Value;
            if (int.TryParse(userIdStr, out int userId))
            {
                var userProfile = await _context.Users.FirstOrDefaultAsync(u => u.IdentityUserId == userId);
                if (userProfile != null)
                {
                    var cart = await _context.Carts
                        .Include(c => c.CartItems)
                        .FirstOrDefaultAsync(c => c.UserId == userProfile.UserId && c.IsActive == true);

                    if (cart != null)
                    {
                        viewModel.ItemCount = cart.CartItems.Sum(i => i.Quantity ?? 0);
                        viewModel.TotalAmount = cart.CartItems.Sum(i => (i.UnitPrice ?? 0) * (i.Quantity ?? 0));
                    }
                }
            }
        }

        return View(viewModel);
    }
}
