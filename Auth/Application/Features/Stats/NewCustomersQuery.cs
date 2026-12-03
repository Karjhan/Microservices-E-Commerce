namespace Application.Features.Stats;

public record NewCustomersQuery(DateOnly? From, DateOnly? To);

public sealed record NewCustomersResult(DateOnly From, DateOnly To, int Count);
