using Application.DTOs;
using MediatR;

namespace Application.Features.Reports.Summary;

public record GetSalesSummaryQuery(DateOnly? From, DateOnly? To, bool ComparePrevious)
    : IRequest<SalesSummaryDto>;
