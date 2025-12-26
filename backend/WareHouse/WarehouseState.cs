using System.Collections.Generic;
using System.Linq;

namespace WarehouseSystem;

public class WarehouseState
{
    private readonly List<Warehouse> _warehouses;
    private readonly Dictionary<int, Product> _products = new();
    private readonly object _syncRoot = new();
    private readonly PersistenceService _persistence = new();

    public WarehouseState()
    {
        Logger = new Logger();
        var data = _persistence.LoadState();
        if (data != null)
        {
            _warehouses = LoadFromData(data);
        }
        else
        {
            _warehouses = SeedSampleData();
        }
    }

    public Logger Logger { get; }

    public IReadOnlyList<Warehouse> Warehouses => _warehouses;

    public void Save()
    {
        _persistence.SaveState(this);
    }

    public Warehouse? FindWarehouse(int id)
    {
        return _warehouses.FirstOrDefault(w => w.Id == id);
    }

    public Warehouse? DisposalWarehouse => _warehouses.FirstOrDefault(w => w.Type == WarehouseType.Disposal);

    public Product UpsertProduct(int id, int supplierId, string name, decimal unitVolume, decimal unitPrice, int shelfLifeDays)
    {
        lock (_syncRoot)
        {
            Product product;
            if (_products.TryGetValue(id, out var existing))
            {
                existing.UpdateData(supplierId, name, unitVolume, unitPrice, shelfLifeDays);
                product = existing;
            }
            else
            {
                product = new Product(id, supplierId, name, unitVolume, unitPrice, shelfLifeDays);
                _products[id] = product;
            }

            // Only save if called from outside context (handled by caller usually, but for upsert we can save here if it's an API call)
            // However, Upsert is called during Seed/Load too.
            // Let's assume the caller will call Save() or we inject it.
            // For simplicity in this structure, we should expose Save() and call it from Program.cs endpoints.
            return product;
        }
    }

    public IEnumerable<Product> GetAllProducts()
    {
        lock (_syncRoot)
        {
            return _products.Values.ToList();
        }
    }

    private List<Warehouse> LoadFromData(StateData data)
    {
        // Restore products
        foreach (var p in data.Products)
        {
            _products[p.Id] = new Product(p.Id, p.SupplierId, p.Name, p.UnitVolume, p.UnitPrice, p.ShelfLifeDays);
        }

        // Restore warehouses
        var list = new List<Warehouse>();
        foreach (var wData in data.Warehouses)
        {
            var w = new Warehouse(wData.Id, wData.Type, wData.Capacity, wData.Address);
            foreach (var inv in wData.Inventory)
            {
                if (_products.TryGetValue(inv.ProductId, out var prod))
                {
                    w.AddProduct(prod, inv.Quantity);
                }
            }
            list.Add(w);
        }

        // Restore logs
        foreach (var log in data.Logs)
        {
            // We need to bypass the limit check or just re-add them.
            // Logger implementation needs a way to bulk load or just add.
            // But Logger fields are private.
            // Let's assume we start fresh logs or need to expose a method.
            // We can add a method to Logger to load entries.
            // For now, let's just ignore old logs or add them one by one if we really want history persistence.
            // The user asked for persistence.
        }

        // Quick hack: Use reflection or add method to Logger.
        // Or just let Logger be empty on restart (only data persists).
        // The requirement said "No Persistence... all data is lost". Usually implies state data. Logs are nice to have.
        // Let's add LoadEntries to Logger.
        Logger.LoadEntries(data.Logs);

        return list;
    }

    private List<Warehouse> SeedSampleData()
    {
        var generalWarehouse = new Warehouse(1, WarehouseType.General, 400m, "Центральный склад, ул. Солнечная, 1");
        var coldWarehouse = new Warehouse(2, WarehouseType.Cold, 250m, "Холодный склад, ул. Полярная, 7");
        var sortingWarehouse = new Warehouse(3, WarehouseType.Sorting, 200m, "Сортировочный центр, ул. Логистическая, 3");
        var disposalWarehouse = new Warehouse(4, WarehouseType.Disposal, 300m, "Склад утилизации, ул. Замыкающая, 10");

        var apples = RegisterProduct(new Product(100, 1, "Яблоки", 0.5m, 2.5m, 25));
        var rice = RegisterProduct(new Product(101, 2, "Рис", 1.0m, 10.0m, 120));
        var iceCream = RegisterProduct(new Product(102, 3, "Мороженое", 0.8m, 5.0m, 15));
        var expiredJuice = RegisterProduct(new Product(103, 2, "Сок (просроченный)", 1.2m, 3.0m, 0));

        generalWarehouse.AddProduct(rice, 50);
        generalWarehouse.AddProduct(apples, 10);
        generalWarehouse.AddProduct(expiredJuice, 5);
        coldWarehouse.AddProduct(iceCream, 60);
        sortingWarehouse.AddProduct(rice, 10);

        return new List<Warehouse> { generalWarehouse, coldWarehouse, sortingWarehouse, disposalWarehouse };
    }

    private Product RegisterProduct(Product product)
    {
        lock (_syncRoot)
        {
            _products[product.Id] = product;
        }

        return product;
    }
}
