using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class CustomerGroup
{
    public int GroupId { get; set; }

    public string GroupName { get; set; } = null!;

    public decimal? DiscountRate { get; set; }

    public string? Description { get; set; }

    public virtual ICollection<CustomerGroupPricing> CustomerGroupPricings { get; set; } = new List<CustomerGroupPricing>();

    public virtual ICollection<Customer> Customers { get; set; } = new List<Customer>();

    public virtual ICollection<DiscountCustomerGroup> DiscountCustomerGroups { get; set; } = new List<DiscountCustomerGroup>();

    public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();
}
