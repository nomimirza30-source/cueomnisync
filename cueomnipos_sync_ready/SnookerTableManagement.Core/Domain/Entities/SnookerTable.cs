using System;
using SnookerTableManagement.Core.Domain.Enums;

namespace SnookerTableManagement.Core.Domain.Entities;

public class SnookerTable
{
    public Guid Id { get; set; }
    public int TableNumber { get; set; }
    public TableStatus Status { get; set; } = TableStatus.Available;
}
