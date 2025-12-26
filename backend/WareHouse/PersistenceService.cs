using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace WarehouseSystem;

public class PersistenceService
{
    private const string DataFileName = "data.json";
    private readonly object _fileLock = new();

    public void SaveState(WarehouseState state)
    {
        lock (_fileLock)
        {
            var data = new StateData
            {
                Warehouses = state.Warehouses.Select(w => new WarehouseData
                {
                    Id = w.Id,
                    Type = w.Type,
                    Capacity = w.Capacity,
                    Address = w.Address,
                    Inventory = w.GetInventorySnapshot().Select(i => new InventoryData
                    {
                        ProductId = i.Product.Id,
                        Quantity = i.Quantity
                    }).ToList()
                }).ToList(),
                Products = state.GetAllProducts().Select(p => new ProductData
                {
                    Id = p.Id,
                    SupplierId = p.SupplierId,
                    Name = p.Name,
                    UnitVolume = p.UnitVolume,
                    UnitPrice = p.UnitPrice,
                    ShelfLifeDays = p.ShelfLifeDays
                }).ToList(),
                Logs = state.Logger.GetEntries().ToList()
            };

            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(DataFileName, json);
        }
    }

    public StateData? LoadState()
    {
        lock (_fileLock)
        {
            if (!File.Exists(DataFileName))
            {
                return null;
            }

            try
            {
                var json = File.ReadAllText(DataFileName);
                return JsonSerializer.Deserialize<StateData>(json);
            }
            catch
            {
                return null;
            }
        }
    }
}

public class StateData
{
    public List<WarehouseData> Warehouses { get; set; } = new();
    public List<ProductData> Products { get; set; } = new();
    public List<LogEntry> Logs { get; set; } = new();
}

public class WarehouseData
{
    public int Id { get; set; }
    public WarehouseType Type { get; set; }
    public decimal Capacity { get; set; }
    public string Address { get; set; } = string.Empty;
    public List<InventoryData> Inventory { get; set; } = new();
}

public class InventoryData
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}

public class ProductData
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal UnitVolume { get; set; }
    public decimal UnitPrice { get; set; }
    public int ShelfLifeDays { get; set; }
}
