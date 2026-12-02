using System.Linq.Expressions;
using Domain.Entities;
using Domain.Enums;

namespace Application.Features.Reports;

public static class RevenueRules
{
    public static readonly Expression<Func<Order, bool>> CountsTowardRevenue =
        o => o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.PaymentFailed;

    public static bool Counts(OrderStatus status) =>
        status != OrderStatus.Cancelled && status != OrderStatus.PaymentFailed;
}
