namespace iM.SSO.Infrastructure.Persistence.Entities;

public abstract class EntityBase<TId>
{
    public TId Id { get; set; } = default!;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    public void SoftDelete(DateTimeOffset now, string? updatedBy)
    {
        IsDeleted = true;
        DeletedAt = now;
        UpdatedAt = now;
        UpdatedBy = updatedBy;
    }
}

public abstract class EntityBase : EntityBase<Guid>;
