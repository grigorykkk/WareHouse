using System;

namespace WarehouseSystem;

public record LogEntry(
    DateTime Timestamp,
    string Message,
    string Operation,
    int? SourceWarehouseId,
    int? TargetWarehouseId,
    int? ProductId,
    int? QuantityChange
);
