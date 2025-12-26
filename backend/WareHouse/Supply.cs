using System;
using System.Collections.Generic;
using System.Linq;

namespace WarehouseSystem;

public class Supply
{
    private readonly List<ProductQuantity> _items;

    public Supply(IEnumerable<ProductQuantity> items)
    {
        if (items == null)
        {
            throw new ArgumentNullException(nameof(items));
        }

        _items = items.Select(i => new ProductQuantity(i.Product, i.Quantity)).ToList();
    }

    public IReadOnlyList<ProductQuantity> Items => _items.AsReadOnly();

    public void AddItem(Product product, int quantity)
    {
        _items.Add(new ProductQuantity(product, quantity));
    }

    public bool Process(IEnumerable<Warehouse> warehouses, Logger logger)
    {
        if (warehouses == null)
        {
            throw new ArgumentNullException(nameof(warehouses));
        }

        if (logger == null)
        {
            throw new ArgumentNullException(nameof(logger));
        }

        var warehouseList = warehouses.ToList();
        if (warehouseList.Count == 0)
        {
            throw new InvalidOperationException("Нет доступных складов для обработки поставки.");
        }

        var targetType = DetermineTargetWarehouseType();
        // Don't pre-calculate the list based on FreeVolume, as it changes.
        // Just filter by type.
        var targetWarehouses = warehouseList.Where(w => w.Type == targetType).ToList();

        if (targetWarehouses.Count == 0)
        {
            throw new InvalidOperationException($"Склады типа {targetType} отсутствуют для размещения поставки.");
        }

        var fullyPlaced = true;

        foreach (var item in _items)
        {
            var remaining = item.Quantity;

            // Re-evaluate target warehouses order for each item to pick the best one at that moment.
            // But to avoid race conditions where we check free volume and then add fails, we just try to add.
            // AddProduct is thread-safe.
            // We can iterate through warehouses sorted by *current* FreeVolume.
            // Note: In a highly concurrent environment, sorting might be slightly stale, but it's a heuristic.

            var sortedWarehouses = targetWarehouses.OrderByDescending(w => w.FreeVolume).ToList();

            foreach (var warehouse in sortedWarehouses)
            {
                if (remaining <= 0)
                {
                    break;
                }

                // Instead of calculating locally and then calling Add, we can rely on AddProduct to do the check atomically.
                // But AddProduct returns false if it doesn't fit *at all* (if we try to add more than free volume).
                // It doesn't support "add as much as possible".
                // So we still need to calculate how much we *think* fits.
                // The issue is: we calculate `amountToPlace`, then call `AddProduct`.
                // If `FreeVolume` decreased in between, `AddProduct` returns false.
                // We should then retry with the new (lower) volume or just move to the next warehouse?
                // Moving to the next warehouse is fine, but we might skip a warehouse that still has *some* space, just not enough for `amountToPlace`.

                // Better approach: Loop until we successfully add something or determine it's full.
                // Or: Modify Warehouse to have "AddUpTo(product, quantity) -> int added".
                // Since I can modify Warehouse.cs, adding `AddProductUpTo` would be the best thread-safe solution.
                // But for now, let's just retry the calculation if it fails.

                // Let's implement a simple retry loop for the current warehouse.
                int retries = 0;
                while (retries < 3 && remaining > 0)
                {
                    var freeVol = warehouse.FreeVolume; // Snapshot
                    var capacityForItem = (int)Math.Floor(freeVol / item.Product.UnitVolume);

                    if (capacityForItem <= 0) break; // Warehouse full for this item

                    var amountToPlace = Math.Min(remaining, capacityForItem);
                    var added = warehouse.AddProduct(item.Product, amountToPlace);

                    if (added)
                    {
                        remaining -= amountToPlace;
                        logger.LogMovement(item.Product, amountToPlace, null, warehouse);
                        break; // Move to next warehouse if we still have remaining, or done.
                        // Wait, if we partially placed it in this warehouse (amountToPlace < remaining),
                        // we loop to next warehouse. So break inner loop?
                        // Yes, we successfully placed a chunk. Now we see if we have remaining.
                        // The loop `foreach (var warehouse ...)` continues.
                    }
                    else
                    {
                        // Failed to add (likely race condition: free volume decreased).
                        // Retry loop will check FreeVolume again.
                        retries++;
                    }
                }
            }

            if (remaining > 0)
            {
                fullyPlaced = false;
                logger.LogNote($"Не хватило места для товара {item.Product.Name}. Осталось {remaining} шт. неразмещёнными.");
            }
        }

        return fullyPlaced;
    }

    private WarehouseType DetermineTargetWarehouseType()
    {
        if (_items.Count == 0)
        {
            throw new InvalidOperationException("Поставка пуста.");
        }

        var allLongShelfLife = _items.All(item => item.Product.ShelfLifeDays >= 30);
        var allShortShelfLife = _items.All(item => item.Product.ShelfLifeDays < 30);

        if (allLongShelfLife)
        {
            return WarehouseType.General;
        }

        if (allShortShelfLife)
        {
            return WarehouseType.Cold;
        }

        return WarehouseType.Sorting;
    }
}
