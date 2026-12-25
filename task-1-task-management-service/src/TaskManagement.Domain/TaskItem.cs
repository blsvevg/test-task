namespace TaskManagement.Domain;

/// <summary>
/// A user task. The entity protects its own rules, so an instance is always valid.
/// </summary>
/// <remarks>
/// Title and description are treated as sensitive: exception messages must never contain their values.
/// </remarks>
public sealed class TaskItem
{
    /// <summary>Maximum number of characters in a title.</summary>
    public const int TitleMaxLength = 200;

    /// <summary>Maximum number of characters in a description.</summary>
    public const int DescriptionMaxLength = 4000;

    private TaskItem(Guid id, string title, string? description, TaskItemStatus status, DateTimeOffset createdAt, DateTimeOffset updatedAt, int version)
    {
        Id = id;
        Title = title;
        Description = description;
        Status = status;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        Version = version;
    }

    /// <summary>Unique identifier.</summary>
    public Guid Id { get; }

    /// <summary>Short name of the task, without surrounding whitespace.</summary>
    public string Title { get; private set; }

    /// <summary>Optional details.</summary>
    public string? Description { get; private set; }

    /// <summary>Current progress.</summary>
    public TaskItemStatus Status { get; private set; }

    /// <summary>When the task was created, in UTC.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>When the task last changed, in UTC. Equals <see cref="CreatedAt"/> until the first change.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Starts at 1 and grows by 1 with every change. Used to detect conflicting updates.</summary>
    public int Version { get; private set; }

    /// <summary>
    /// Creates a new task.
    /// </summary>
    /// <param name="title">Required title, at most <see cref="TitleMaxLength"/> characters.</param>
    /// <param name="description">Optional description, at most <see cref="DescriptionMaxLength"/> characters.</param>
    /// <param name="status">Initial status.</param>
    /// <param name="now">Current time.</param>
    /// <returns>A valid task with version 1.</returns>
    /// <exception cref="ArgumentException">A value breaks a rule.</exception>
    public static TaskItem Create(string title, string? description, TaskItemStatus status, DateTimeOffset now)
    {
        var timestamp = ToStoredPrecision(now);
        return new TaskItem(
            Guid.NewGuid(),
            ValidateTitle(title),
            ValidateDescription(description),
            ValidateStatus(status),
            timestamp,
            timestamp,
            version: 1);
    }

    /// <summary>
    /// Replaces all editable fields. If nothing differs, the task stays untouched.
    /// </summary>
    /// <param name="title">New title.</param>
    /// <param name="description">New description.</param>
    /// <param name="status">New status. Any change is allowed.</param>
    /// <param name="now">Current time.</param>
    /// <returns>The fields that changed; empty if nothing did.</returns>
    /// <exception cref="ArgumentException">A value breaks a rule.</exception>
    public IReadOnlyList<TaskItemField> Update(string title, string? description, TaskItemStatus status, DateTimeOffset now)
    {
        // Validate everything first, so a failure cannot leave the task half updated.
        var newTitle = ValidateTitle(title);
        var newDescription = ValidateDescription(description);
        var newStatus = ValidateStatus(status);

        var changed = new List<TaskItemField>(capacity: 3);
        if (!string.Equals(Title, newTitle, StringComparison.Ordinal))
        {
            changed.Add(TaskItemField.Title);
        }

        if (!string.Equals(Description, newDescription, StringComparison.Ordinal))
        {
            changed.Add(TaskItemField.Description);
        }

        if (Status != newStatus)
        {
            changed.Add(TaskItemField.Status);
        }

        if (changed.Count == 0)
        {
            return changed;
        }

        Title = newTitle;
        Description = newDescription;
        Status = newStatus;

        // The clock of another instance may be slightly behind; time must not appear to run backwards.
        var timestamp = ToStoredPrecision(now);
        UpdatedAt = timestamp > UpdatedAt ? timestamp : UpdatedAt;
        Version++;
        return changed;
    }

    /// <summary>
    /// Brings a title into the form in which it is stored.
    /// </summary>
    /// <param name="title">Title as entered.</param>
    /// <returns>The title without surrounding whitespace.</returns>
    public static string NormalizeTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        return title.Trim();
    }

    private static string ValidateTitle(string title)
    {
        var normalized = NormalizeTitle(title);
        if (normalized.Length == 0)
        {
            throw new ArgumentException("Title must not be empty.", nameof(title));
        }

        if (normalized.Length > TitleMaxLength)
        {
            throw new ArgumentException($"Title must not exceed {TitleMaxLength} characters.", nameof(title));
        }

        return RejectNullCharacter(normalized, nameof(title));
    }

    private static string? ValidateDescription(string? description)
    {
        if (description is null)
        {
            return null;
        }

        if (description.Length > DescriptionMaxLength)
        {
            throw new ArgumentException($"Description must not exceed {DescriptionMaxLength} characters.", nameof(description));
        }

        return RejectNullCharacter(description, nameof(description));
    }

    private static TaskItemStatus ValidateStatus(TaskItemStatus status) =>
        Enum.IsDefined(status) ? status : throw new ArgumentException("Status is not a known value.", nameof(status));

    // PostgreSQL text columns cannot store U+0000.
    private static string RejectNullCharacter(string value, string parameterName) =>
        value.Contains('\0', StringComparison.Ordinal)
            ? throw new ArgumentException("Text must not contain null characters.", parameterName)
            : value;

    // PostgreSQL stores microseconds. Truncating here keeps the first response equal to later reads.
    private static DateTimeOffset ToStoredPrecision(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
