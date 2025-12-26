using System;
using System.Collections.Generic;
using System.Linq;

namespace WarehouseSystem;

public class Logger
{
    private readonly List<LogEntry> _entries = new();
    private readonly object _syncRoot = new();
    private const int MaxEntries = 1000;

    public void LogMovement(Product product, int quantity, Warehouse? source, Warehouse? destination)
    {
        if (product == null)
        {
            throw new ArgumentNullException(nameof(product));
        }

        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        }

        var sourceLabel = source == null ? "Поставка" : $"Склад {source.Id} ({source.Type})";
        var destinationLabel = destination == null ? "Нет назначения" : $"Склад {destination.Id} ({destination.Type})";
        var message = $"{product.Name} x{quantity} | {sourceLabel} -> {destinationLabel}";

        var operation = source == null ? "Supply" : "Transfer";

        var entry = new LogEntry(
            DateTime.Now,
            message,
            operation,
            source?.Id,
            destination?.Id,
            product.Id,
            quantity
        );

        AddEntry(entry);
    }

    public void LogNote(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        var entry = new LogEntry(
            DateTime.Now,
            message,
            "Log",
            null,
            null,
            null,
            null
        );

        AddEntry(entry);
    }

    private void AddEntry(LogEntry entry)
    {
        lock (_syncRoot)
        {
            _entries.Add(entry);
            if (_entries.Count > MaxEntries)
            {
                _entries.RemoveAt(0);
            }
        }
    }

    public IReadOnlyCollection<LogEntry> GetEntries()
    {
        lock (_syncRoot)
        {
            return _entries.ToList().AsReadOnly();
        }
    }

    public void LoadEntries(IEnumerable<LogEntry> entries)
    {
        lock (_syncRoot)
        {
            _entries.Clear();
            _entries.AddRange(entries);
        }
    }
}
