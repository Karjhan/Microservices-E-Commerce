using Shared.Security.Authorization;

namespace Application.Features.Ingest;

public sealed class AdminRequestFilter(ICurrentUser user)
{
    public bool ShouldDrop => user.IsAdmin;
}
