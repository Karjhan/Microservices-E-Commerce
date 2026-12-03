using Domain.Entities;

namespace Application.Features.Ingest;

public static class VisitSessionizer
{
    public static readonly TimeSpan InactivityWindow = TimeSpan.FromMinutes(30);

    public static bool ContinuesVisit(DateTime lastSeenAt, DateTime occurredAt) =>
        occurredAt - lastSeenAt < InactivityWindow;

    public static Visit Assign(Visit? current, byte[] visitorHash, string sessionKey, DateTime occurredAt) =>
        current is not null && ContinuesVisit(current.LastSeenAt, occurredAt)
            ? current
            : Visit.Start(visitorHash, sessionKey, occurredAt);
}
