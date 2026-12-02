using Application.Abstractions.Filtering;

namespace Infrastructure.Bots;

public class BotDetector : IBotDetector
{
    public bool IsBot(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return true;
        }

        foreach (var signature in BotSignatureList.Signatures)
        {
            if (userAgent.Contains(signature, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}