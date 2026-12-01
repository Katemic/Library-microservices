namespace Loan.Models;

/// <summary>Loan rules, bound from the "Loan" config section.</summary>
public class LoanOptions
{
    /// <summary>How many days a loan lasts before it is due.</summary>
    public int LoanPeriodDays { get; set; } = 30;

    /// <summary>The fine given when a loan becomes overdue.</summary>
    public decimal FineAmount { get; set; } = 10.00m;

    /// <summary>How many days the loaner has to pay a fine before it becomes overdue.</summary>
    public int FinePaymentDays { get; set; } = 14;
}
