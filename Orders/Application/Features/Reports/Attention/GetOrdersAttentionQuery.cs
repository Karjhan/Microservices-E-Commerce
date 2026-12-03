using Application.DTOs;
using MediatR;

namespace Application.Features.Reports.Attention;

public record GetOrdersAttentionQuery(DateOnly? From, DateOnly? To, int? Limit)
    : IRequest<AttentionOrdersDto>;
