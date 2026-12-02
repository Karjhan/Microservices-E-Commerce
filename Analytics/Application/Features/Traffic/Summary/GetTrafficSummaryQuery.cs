using Application.DTOs;
using MediatR;

namespace Application.Features.Traffic.Summary;

public record GetTrafficSummaryQuery(DateOnly? From, DateOnly? To, bool ComparePrevious)
    : IRequest<TrafficSummaryDto>;