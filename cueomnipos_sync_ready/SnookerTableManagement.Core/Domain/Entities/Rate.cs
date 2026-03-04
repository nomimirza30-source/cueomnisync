using System;

namespace SnookerTableManagement.Core.Domain.Entities;

public class Rate
{
    public Guid Id { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal PeakRate { get; set; }
    public TimeSpan? PeakStartTime { get; set; }
    public TimeSpan? PeakEndTime { get; set; }
    public decimal MemberRate { get; set; }
}
