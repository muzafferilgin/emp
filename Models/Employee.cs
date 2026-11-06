using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class Employee
{
    public int EmployeeId { get; set; }

    public string? Title { get; set; }

    public int? AddressId { get; set; }

    public string? Department { get; set; }

    public decimal? Salary { get; set; }

    public string? Notes { get; set; }

    public int? CustomerId { get; set; }

    public int? UserId { get; set; }

    public int? GroupId { get; set; }

    public virtual Address? Address { get; set; }

    public virtual Customer? Customer { get; set; }

    public virtual CustomerGroup? Group { get; set; }

    public virtual User? User { get; set; }

    public int? ManagerId { get; set; }

    public virtual Employee? Manager { get; set; }

    public virtual ICollection<Employee> DirectReports { get; set; } = new List<Employee>();
}
