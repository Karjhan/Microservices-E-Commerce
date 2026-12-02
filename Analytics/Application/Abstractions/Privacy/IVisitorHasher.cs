namespace Application.Abstractions.Privacy;

public interface IVisitorHasher
{
    byte[] Hash(byte[] salt, string? clientAddress, string? userAgent);
}
