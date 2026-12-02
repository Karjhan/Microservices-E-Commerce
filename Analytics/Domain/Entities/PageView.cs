namespace Domain.Entities;

public class PageView
{
    public long Id { get; set; }
    public DateTime OccurredAt { get; set; }
    public long VisitId { get; set; }
    public string Path { get; set; } = string.Empty;
    public Guid? ProductId { get; set; }

    public Visit? Visit { get; set; }
}
