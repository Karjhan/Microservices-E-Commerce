using Application.DTOs;
using MediatR;

namespace Application.Features.Traffic.TopSearches;

public record GetTopSearchesQuery(DateOnly? From, DateOnly? To, int? Limit) : IRequest<TopSearchesDto>;