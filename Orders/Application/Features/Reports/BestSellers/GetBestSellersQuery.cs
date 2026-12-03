using Application.Abstractions.Persistence;
using Application.DTOs;
using MediatR;

namespace Application.Features.Reports.BestSellers;

public record GetBestSellersQuery(DateOnly? From, DateOnly? To, BestSellerSort? SortBy, int? Limit)
    : IRequest<BestSellersDto>;
