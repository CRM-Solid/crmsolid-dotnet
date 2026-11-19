using System;
using System.Collections.Generic;

namespace Pinlyx.Models;

/// <summary>
/// An outbound message sequence (campaign). Status is "active"/"paused"/"completed"/"cancelled" —
/// kept as text so the SDK never breaks if the server adds a status.
/// </summary>
public record Sequence
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public int DailyLimit { get; init; }
    public int TotalTargets { get; init; }
    public int ProcessedTargets { get; init; }
    public int SuccessfulTargets { get; init; }
    public int FailedTargets { get; init; }

    /// <summary>True = multi-channel outreach engine; false = legacy Telegram-only blast.</summary>
    public bool IsMultiChannel { get; init; }

    /// <summary>Enabled channel names (e.g. "telegram", "email"). Empty for legacy Telegram-only sequences.</summary>
    public IReadOnlyList<string> Channels { get; init; } = Array.Empty<string>();

    /// <summary>Stop sending to a contact as soon as they reply on any channel.</summary>
    public bool StopOnReply { get; init; }

    /// <summary>Per-contact enrollment funnel. All zeros for legacy Telegram-only sequences.</summary>
    public SequenceFunnel Funnel { get; init; } = new();

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? LastProcessedAt { get; init; }
}

/// <summary>Per-contact enrollment funnel for a sequence (from <c>sequence_enrollments</c>).</summary>
public sealed record SequenceFunnel
{
    /// <summary>Total contacts ever enrolled (sum of all statuses).</summary>
    public int Enrolled { get; init; }
    public int Active { get; init; }
    public int Replied { get; init; }
    public int Completed { get; init; }
    public int Bounced { get; init; }
    public int Failed { get; init; }
}

/// <summary>A single message step within a sequence.</summary>
public sealed record SequenceStep
{
    public int Step { get; init; }
    public int DelayDays { get; init; }

    /// <summary>Extra delay in hours on top of <see cref="DelayDays"/> (lets steps fire sub-day).</summary>
    public int DelayHours { get; init; }

    /// <summary>Channel this step sends on: "auto"/"telegram"/"email"/"x"/"social".</summary>
    public string Channel { get; init; } = string.Empty;

    public string Preview { get; init; } = string.Empty;
}

/// <summary>Full sequence detail with steps and job counts (<c>GET /v1/sequences/{id}</c>).</summary>
public sealed record SequenceDetail : Sequence
{
    public string? Description { get; init; }
    public int PendingJobs { get; init; }
    public int ProcessedJobs { get; init; }
    public IReadOnlyList<SequenceStep> Steps { get; init; } = Array.Empty<SequenceStep>();
}

/// <summary>Result of a pause/resume operation (idempotent).</summary>
public sealed record SequenceStatusResult
{
    public int Id { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
