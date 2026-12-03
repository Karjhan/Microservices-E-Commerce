using Application.DTOs;
using MediatR;

namespace Application.Features.Traffic.PageViewsSeries;

public record GetPageViewsSeriesQuery(DateOnly? From, DateOnly? To) : IRequest<PageViewsSeriesDto>;