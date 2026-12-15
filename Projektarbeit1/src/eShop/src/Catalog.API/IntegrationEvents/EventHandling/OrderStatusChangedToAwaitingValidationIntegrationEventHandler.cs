namespace eShop.Catalog.API.IntegrationEvents.EventHandling;

public class OrderStatusChangedToAwaitingValidationIntegrationEventHandler(
    CatalogContext catalogContext,
    ICatalogIntegrationEventService catalogIntegrationEventService,
    IConfiguration configuration,
    ILogger<OrderStatusChangedToAwaitingValidationIntegrationEventHandler> logger) :
    IIntegrationEventHandler<OrderStatusChangedToAwaitingValidationIntegrationEvent>
{
    public async Task Handle(OrderStatusChangedToAwaitingValidationIntegrationEvent @event)
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        logger.LogInformation("Handling integration event: {IntegrationEventId} - ({@IntegrationEvent})", @event.Id, @event);

        var confirmedOrderStockItems = new List<ConfirmedOrderStockItem>();

        foreach (var orderStockItem in @event.OrderStockItems)
        {
            var catalogItem = await catalogContext.CatalogItems.FindAsync(orderStockItem.ProductId);
            if (catalogItem is not null)
            {
                var hasStock = catalogItem.AvailableStock >= orderStockItem.Units;
                var confirmedOrderStockItem = new ConfirmedOrderStockItem(catalogItem.Id, hasStock);

                if (logger.IsEnabled(LogLevel.Trace))
                {
                    logger.LogTrace(
                        "Checked stock for order {OrderId}, product {ProductId}: requested={Requested}, available={Available}, hasStock={HasStock}",
                        @event.OrderId, catalogItem.Id, orderStockItem.Units, catalogItem.AvailableStock, hasStock);
                }

                confirmedOrderStockItems.Add(confirmedOrderStockItem);
            }
        }

        // Fehler F4 (Projektarbeit): Fehler in der Geschäftslogik wird verschluckt.
        // Die Prüfung "scheitert", die Ausnahme wird gefangen und nur auf Debug geloggt.
        // Es wird kein Ergebnis-Ereignis veröffentlicht -> Bestellung bleibt in "AwaitingValidation" hängen.
        if (configuration.GetValue<bool>("Faults:SwallowStockValidation"))
        {
            try
            {
                throw new InvalidOperationException($"Stock validation failed for order {@event.OrderId}");
            }
            catch (InvalidOperationException ex)
            {
                logger.LogDebug(ex, "Stock validation skipped");
                return;
            }
        }

        var allInStock = !confirmedOrderStockItems.Any(c => !c.HasStock);
        var confirmedIntegrationEvent = allInStock
            ? (IntegrationEvent)new OrderStockConfirmedIntegrationEvent(@event.OrderId)
            : new OrderStockRejectedIntegrationEvent(@event.OrderId, confirmedOrderStockItems);

        if (logger.IsEnabled(LogLevel.Debug))
        {
            var elapsedMs = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            logger.LogDebug(
                "Stock validation completed for order {OrderId}: items={ItemCount}, allInStock={AllInStock} in {ElapsedMs:F1} ms",
                @event.OrderId, confirmedOrderStockItems.Count, allInStock, elapsedMs);
        }

        await catalogIntegrationEventService.SaveEventAndCatalogContextChangesAsync(confirmedIntegrationEvent);
        await catalogIntegrationEventService.PublishThroughEventBusAsync(confirmedIntegrationEvent);
    }
}
