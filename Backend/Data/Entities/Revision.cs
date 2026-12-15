namespace BakedWithLove.Api.Data.Entities;

public sealed class SiteState
{
    public int Id { get; init; } = 1;
    public Guid? PublishedRevisionId { get; set; }
    public Guid? DraftRevisionId { get; set; }
    public long Sequence { get; set; }
}

/// <summary>PublishedAtUtc distingue una revisión histórica de la única revisión editable.</summary>
public sealed class Revision
{
    public Guid Id { get; init; }
    public Guid? BaseRevisionId { get; init; }
    public Guid? RestoredFromId { get; init; }
    public required string AuthorId { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime? PublishedAtUtc { get; set; }
    public long DraftVersion { get; set; }
    public int MiddayStarts { get; set; }
    public int AfternoonStarts { get; set; }
}
