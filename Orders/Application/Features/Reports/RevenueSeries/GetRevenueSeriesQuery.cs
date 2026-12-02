using Application.DTOs;
using MediatR;

namespace Application.Features.Reports.RevenueSeries;

public record GetRevenueSeriesQuery(DateOnly? From, DateOnly? To) : IRequest<RevenueSeriesDto>;
