using Application.Abstractions.Privacy;

namespace UnitTests.Helpers;

public sealed class FakeSaltProvider(byte[]? salt = null) : IDailySaltProvider
{
    public byte[] Salt { get; set; } = salt ?? Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
    public List<DateOnly> RequestedDays { get; } = [];

    public Task<byte[]> GetSaltAsync(DateOnly day, CancellationToken ct)
    {
        RequestedDays.Add(day);
        return Task.FromResult(Salt);
    }
}