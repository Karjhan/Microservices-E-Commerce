using Application.DTOs;
using MediatR;

namespace Application.Features.Reports.Summary;

public record GetPaymentsSummaryQuery(DateOnly? From, DateOnly? To, bool ComparePrevious)
    : IRequest<PaymentsSummaryDto>;
