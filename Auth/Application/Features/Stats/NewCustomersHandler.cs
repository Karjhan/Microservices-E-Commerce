using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shared.Security.Authorization;
using Shared.Security.Time;

namespace Application.Features.Stats;

public class NewCustomersHandler
{
    private readonly AuthDbContext _db;
    private readonly StoreCalendar _calendar;

    public NewCustomersHandler(AuthDbContext db, StoreCalendar calendar)
    {
        _db = db;
        _calendar = calendar;
    }

    public async Task<NewCustomersResult> Handle(NewCustomersQuery query, CancellationToken cancellationToken = default)
    {
        var period = ReportPeriod.Create(query.From, query.To, _calendar);
        var from = period.Utc.StartUtc.UtcDateTime;
        var to = period.Utc.EndUtc.UtcDateTime;

        var count = await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == Roles.Customer && u.CreatedAt >= from && u.CreatedAt < to)
            .CountAsync(cancellationToken);

        return new NewCustomersResult(period.From, period.To, count);
    }
}
