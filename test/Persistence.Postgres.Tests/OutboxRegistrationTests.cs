using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Outbox;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class OutboxRegistrationTests
{
    [Fact]
    public void AnEventNeedsTheContextToHaveAnOutbox()
    {
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddOutboxEvent<ShopContext, ItemAdded, ItemAddedHandler>("item-added"));

        Assert.Equal("ShopContext has no outbox. Call AddOutbox<ShopContext> first.", exception.Message);
    }

    [Fact]
    public void TwoEventTypesCannotShareAName()
    {
        var services = new ServiceCollection().AddOutbox<ShopContext>(new OutboxSettings { JobName = "shop-outbox" });
        services.AddOutboxEvent<ShopContext, ItemAdded, ItemAddedHandler>("item-changed");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddOutboxEvent<ShopContext, ItemRemoved, ItemRemovedHandler>("item-changed"));

        Assert.Equal("ItemAdded already has the name 'item-changed' in ShopContext's outbox. Give ItemRemoved another name.", exception.Message);
    }

    [Fact]
    public void AnEventTypeIsAddedOnce()
    {
        var services = new ServiceCollection().AddOutbox<ShopContext>(new OutboxSettings { JobName = "shop-outbox" });
        services.AddOutboxEvent<ShopContext, ItemAdded, ItemAddedHandler>("item-added");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddOutboxEvent<ShopContext, ItemAdded, ItemAddedHandler>("item-added-again"));

        Assert.Equal("ItemAdded is already an event of ShopContext's outbox, named 'item-added'.", exception.Message);
    }

    [Fact]
    public void AContextHasOneOutbox()
    {
        var services = new ServiceCollection().AddOutbox<ShopContext>(new OutboxSettings { JobName = "shop-outbox" });

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddOutbox<ShopContext>(new OutboxSettings { JobName = "other-outbox" }));

        Assert.Equal("ShopContext already has an outbox.", exception.Message);
    }

    [Fact]
    public void TheBuildersFormsRegisterTheOutboxAndItsEventsOnItsServicesAndReturnIt()
    {
        var builder = TestHosts.Builder("Host=unused");

        var returned = builder.AddOutbox<ShopContext>(new OutboxSettings { JobName = "shop-outbox" })
            .AddOutboxEvent<ShopContext, ItemAdded, ItemAddedHandler>("item-added");

        Assert.Same(builder, returned);
        Assert.Single(builder.Services, d => d.ServiceType == typeof(IOutbox<ShopContext>));
        Assert.Equal(typeof(ItemAddedHandler), Assert.Single(builder.Services, d => d.ServiceType == typeof(IOutboxHandler<ItemAdded>)).ImplementationType);
    }
}
