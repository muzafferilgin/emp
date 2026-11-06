using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Address
{
    public int AddressId { get; set; }

    public int? CustomerId { get; set; }

    public string? AddressName { get; set; }

    public string? AddressType { get; set; }

    public string? FullName { get; set; }

    public string? FaxNumber { get; set; }

    public string? CellPhone { get; set; }

    public string? HomePhone { get; set; }

    public string? Extension { get; set; }

    public string? AddressLine1 { get; set; }

    public string? AddressLine2 { get; set; }

    public string? City { get; set; }

    public string? District { get; set; }

    public string? PostalCode { get; set; }

    public bool? IsDefault { get; set; }

    public bool IsDeleted { get; set; } = false;

    public virtual Customer? Customer { get; set; }

    public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();

    public virtual ICollection<Order> OrderBillingAddresses { get; set; } = new List<Order>();

    public virtual ICollection<Order> OrderShippingAddresses { get; set; } = new List<Order>();
}
