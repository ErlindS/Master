namespace eShop.Ordering.API.Application.Commands;

using eShop.Ordering.Domain.AggregatesModel.OrderAggregate;

// Regular CommandHandler
public class CreateOrderCommandHandler
    : IRequestHandler<CreateOrderCommand, bool>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IIdentityService _identityService;
    private readonly IMediator _mediator;
    private readonly IOrderingIntegrationEventService _orderingIntegrationEventService;
    private readonly ILogger<CreateOrderCommandHandler> _logger;
    private readonly IConfiguration _configuration;

    // Using DI to inject infrastructure persistence Repositories
    public CreateOrderCommandHandler(IMediator mediator,
        IOrderingIntegrationEventService orderingIntegrationEventService,
        IOrderRepository orderRepository,
        IIdentityService identityService,
        ILogger<CreateOrderCommandHandler> logger,
        IConfiguration configuration)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _orderRepository = orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
        _identityService = identityService ?? throw new ArgumentNullException(nameof(identityService));
        _mediator = mediator ?? throw new ArgumentNullException(nameof(mediator));
        _orderingIntegrationEventService = orderingIntegrationEventService ?? throw new ArgumentNullException(nameof(orderingIntegrationEventService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<bool> Handle(CreateOrderCommand message, CancellationToken cancellationToken)
    {
        var totalStart = System.Diagnostics.Stopwatch.GetTimestamp();

        // Fehler F5 (Projektarbeit): Dienst rechnet zu lange (echte CPU-Last, kein Task.Delay).
        var cpuBurnMs = _configuration.GetValue<int>("Faults:CpuBurnMs");
        if (cpuBurnMs > 0)
        {
            BurnCpu(TimeSpan.FromMilliseconds(cpuBurnMs));
        }

        var prepMs = System.Diagnostics.Stopwatch.GetElapsedTime(totalStart).TotalMilliseconds;

        // Add Integration event to clean the basket
        var eventStart = System.Diagnostics.Stopwatch.GetTimestamp();
        var orderStartedIntegrationEvent = new OrderStartedIntegrationEvent(message.UserId);
        await _orderingIntegrationEventService.AddAndSaveEventAsync(orderStartedIntegrationEvent);
        var eventMs = System.Diagnostics.Stopwatch.GetElapsedTime(eventStart).TotalMilliseconds;

        // Add/Update the Buyer AggregateRoot
        // DDD patterns comment: Add child entities and value-objects through the Order Aggregate-Root
        // methods and constructor so validations, invariants and business logic 
        // make sure that consistency is preserved across the whole aggregate
        var address = new Address(message.Street, message.City, message.State, message.Country, message.ZipCode);
        var order = new Order(message.UserId, message.UserName, address, message.CardTypeId, message.CardNumber, message.CardSecurityNumber, message.CardHolderName, message.CardExpiration);

        var itemCount = 0;
        foreach (var item in message.OrderItems)
        {
            itemCount++;
            if (_logger.IsEnabled(LogLevel.Trace))
            {
                _logger.LogTrace(
                    "Adding order item {ProductId} ({ProductName}) x{Units} @ {UnitPrice} for user {UserId}",
                    item.ProductId, item.ProductName, item.Units, item.UnitPrice, message.UserId);
            }
            order.AddOrderItem(item.ProductId, item.ProductName, item.UnitPrice, item.Discount, item.PictureUrl, item.Units);
        }

        _logger.LogInformation("Creating Order - Order: {@Order}", order);

        var dbStart = System.Diagnostics.Stopwatch.GetTimestamp();
        _orderRepository.Add(order);
        var saved = await _orderRepository.UnitOfWork.SaveEntitiesAsync(cancellationToken);
        var dbMs = System.Diagnostics.Stopwatch.GetElapsedTime(dbStart).TotalMilliseconds;
        var totalMs = System.Diagnostics.Stopwatch.GetElapsedTime(totalStart).TotalMilliseconds;

        if (_logger.IsEnabled(LogLevel.Debug))
        {
            _logger.LogDebug(
                "CreateOrder step timings for user {UserId}: prep={PrepMs:F1} ms, saveEvent={EventMs:F1} ms, dbSave={DbMs:F1} ms, total={TotalMs:F1} ms, saved={Saved}",
                message.UserId, prepMs, eventMs, dbMs, totalMs, saved);
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Finished CreateOrder for user {UserId} with {ItemCount} items in {ElapsedMs:F1} ms (saved={Saved})",
                message.UserId, itemCount, totalMs, saved);
        }

        return saved;
    }

    private static void BurnCpu(TimeSpan duration)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Span<byte> buffer = stackalloc byte[32];
        while (sw.Elapsed < duration)
        {
            System.Security.Cryptography.SHA256.HashData(buffer, buffer);
        }
    }
}


// Use for Idempotency in Command process
public class CreateOrderIdentifiedCommandHandler : IdentifiedCommandHandler<CreateOrderCommand, bool>
{
    public CreateOrderIdentifiedCommandHandler(
        IMediator mediator,
        IRequestManager requestManager,
        ILogger<IdentifiedCommandHandler<CreateOrderCommand, bool>> logger)
        : base(mediator, requestManager, logger)
    {
    }

    protected override bool CreateResultForDuplicateRequest()
    {
        return true; // Ignore duplicate requests for creating order.
    }
}
