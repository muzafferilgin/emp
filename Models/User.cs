using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class User
{
    public int UserId { get; set; }

    public string FirstName { get; set; } = null!;

    public string LastName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public int? IdentityUserId { get; set; }

    public int? CustomerId { get; set; }

    public string? Role { get; set; }

    public virtual Customer? Customer { get; set; }

    public bool IsDeleted { get; set; } = false;

    public DateTime? CreatedAt { get; set; }

    public virtual ICollection<AllImage> AllImages { get; set; } = new List<AllImage>();

    public virtual ICollection<Cart> Carts { get; set; } = new List<Cart>();

    public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();

    public virtual AuthUser? IdentityUser { get; set; }

    public virtual ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();

    public virtual ICollection<ManufacturerRating> ManufacturerRatings { get; set; } = new List<ManufacturerRating>();

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    public virtual ICollection<PriceHistory> PriceHistories { get; set; } = new List<PriceHistory>();

    public virtual ICollection<ProductReview> ProductReviews { get; set; } = new List<ProductReview>();

    public virtual ICollection<Supplier> Suppliers { get; set; } = new List<Supplier>();
}
