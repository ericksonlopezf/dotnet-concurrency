// Copyright © Erickson Lopez. MIT License.
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Showcase.Models;

namespace EricksonLopez.Concurrency.Showcase.Resolvers;

/// <summary>
/// Provides domain-specific conflict resolution for <see cref="ProductInventory"/> entities.
/// </summary>
public sealed class ShowcaseInventoryConflictResolver : IConcurrencyConflictResolver<ProductInventory>
{
    public ValueTask<ConflictResolution<ProductInventory>> ResolveAsync(
        ProductInventory proposedEntity,
        ProductInventory? currentDatabaseEntity,
        ConcurrencyConflict conflict,
        CancellationToken cancellationToken = default)
    {
        if (currentDatabaseEntity is null)
        {
            return ValueTask.FromResult(ConflictResolution.Rejected<ProductInventory>("The product no longer exists in the catalog."));
        }

        // Reconcile strictly using the incremental reservation delta rather than cumulative ReservedStock
        int reservationDelta = proposedEntity.PendingReservationDelta > 0
            ? proposedEntity.PendingReservationDelta
            : proposedEntity.ReservedStock - currentDatabaseEntity.ReservedStock;

        if (reservationDelta <= 0)
        {
            return ValueTask.FromResult(ConflictResolution.Rejected<ProductInventory>("Cannot infer a positive reservation delta without PendingReservationDelta."));
        }

        if (currentDatabaseEntity.AvailableStock >= reservationDelta)
        {
            var merged = new ProductInventory(
                proposedEntity.Id,
                proposedEntity.Sku,
                currentDatabaseEntity.AvailableStock - reservationDelta,
                currentDatabaseEntity.ReservedStock + reservationDelta,
                currentDatabaseEntity.Version + 1);

            return ValueTask.FromResult(ConflictResolution.Merged(merged, "Incremental stock reservation delta reconciled with database state."));
        }

        return ValueTask.FromResult(ConflictResolution.Rejected<ProductInventory>("Insufficient stock during concurrent reconciliation."));
    }
}
