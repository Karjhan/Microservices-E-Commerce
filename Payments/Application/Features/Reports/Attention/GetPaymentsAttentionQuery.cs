using Application.DTOs;
using MediatR;

namespace Application.Features.Reports.Attention;

public record GetPaymentsAttentionQuery(DateOnly? From, DateOnly? To, int? Page, int? PageSize)
    : IRequest<PaginatedListDto<AttentionPaymentDto>>;
