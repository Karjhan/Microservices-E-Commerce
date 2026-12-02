namespace Application.Abstractions.Privacy;

public interface IDailySaltProvider
{
    Task<byte[]> GetSaltAsync(DateOnly day, CancellationToken ct);
}
