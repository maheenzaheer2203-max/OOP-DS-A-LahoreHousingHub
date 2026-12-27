namespace HousingHub;

internal enum Role { SuperAdmin, Moderator, Agency, Agent, Buyer }

internal sealed record User(int Id, string Name, Role Role, int? AgencyId)
{
    public bool ReviewsDocuments => Role is Role.SuperAdmin or Role.Moderator;
    public bool ManagesListings => ReviewsDocuments || Role is Role.Agent or Role.Agency;
}

internal sealed record Estimate(decimal Total, decimal DownPayment, decimal Balance,
    decimal RegularInstallment, decimal FinalInstallment)
{
    public static Estimate Calculate(decimal price, decimal charges, decimal downPayment, int installments)
    {
        if (price < 0 || charges < 0 || downPayment < 0 ||
            price > 9_999_999_999_999_999.99m || charges > 9_999_999_999_999_999.99m)
            throw new ArgumentException("Enter valid non-negative PKR amounts.");
        if (installments is < 1 or > 1200)
            throw new ArgumentException("Enter between 1 and 1,200 installments.");
        price = decimal.Round(price, 2, MidpointRounding.AwayFromZero);
        charges = decimal.Round(charges, 2, MidpointRounding.AwayFromZero);
        downPayment = decimal.Round(downPayment, 2, MidpointRounding.AwayFromZero);
        decimal total = price + charges;
        if (downPayment > total)
            throw new ArgumentException("The down payment cannot exceed the total.");
        decimal balance = total - downPayment;
        decimal regular = decimal.Floor(balance * 100 / installments) / 100;
        return new(total, downPayment, balance, regular, balance - regular * (installments - 1));
    }
}
