namespace Domain.Entities;

public class DailyVisitorSalt
{
    public DateOnly Day { get; set; }
    public byte[] Salt { get; set; } = [];
}
