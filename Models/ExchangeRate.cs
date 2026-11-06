using System;
using System.Collections.Generic;

namespace EMP.Models;

public partial class ExchangeRate
{
    public int RateId { get; set; }

    public string CurrencyCode { get; set; } = null!;

    public decimal RateValue { get; set; }

    public DateTime RateDate { get; set; }

    public bool? IsActive { get; set; }
}
