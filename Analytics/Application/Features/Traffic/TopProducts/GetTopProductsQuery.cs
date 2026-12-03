using Application.DTOs;
using MediatR;

namespace Application.Features.Traffic.TopProducts;

public record GetTopProductsQuery(DateOnly? From, DateOnly? To, int? Limit) : IRequest<TopProductsDto>;