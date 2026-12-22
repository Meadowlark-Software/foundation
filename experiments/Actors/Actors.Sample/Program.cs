using Meadowlark.Foundation.Actors;
using Meadowlark.Foundation.Actors.Nats;
using Meadowlark.Foundation.Actors.Sample;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;
using NATS.Client.KeyValueStore;

#pragma warning disable RS0030 // The sample is this one file and has no test, so an injected console would only hide what it shows.

// Run "bank-1" and "bank-2" in two processes, then "client" or "transfers" in a third; the server's address may follow the name.
var name = args is [var given, ..] ? given : "client";
var url = args is [_, var server] ? server : "nats://localhost:4222";
var cancellationToken = CancellationToken.None;

await using var nats = new NatsConnection(new NatsOpts { Url = url });
var commands = new CommandInboxOptions { Stream = "bank", SubjectPrefix = "bank.accounts", Consumer = "accounts" };
var jetStream = new NatsJSContext(nats);
await jetStream.CreateOrUpdateStreamAsync(new StreamConfig(commands.Stream, [$"{commands.SubjectPrefix}.*"]), cancellationToken);

// The same in every process: who owns which account.
var placement = new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["accounts"] = ["bank-1", "bank-2"] });
var store = await NatsActorStore.OpenAsync(nats, new NatsKVConfig("actors"), cancellationToken);
var options = new ActorNodeOptions { Name = name, ActorFailed = (actor, error) => Console.WriteLine($"{actor} stopped: {error.Message}") };
await using var node = new ActorNode(options, placement, new NatsActorTransport(nats), TimeProvider.System, store);

if (name is not ("client" or "transfers"))
{
    node.Serve(AccountMessage.Kind, _ => new Account(node, name));
    await node.StartAsync(cancellationToken);
    await using var inbox = await CommandInbox.StartAsync(nats, node, AccountMessage.Kind, commands, cancellationToken);

    Console.WriteLine($"{name} is running. Press Ctrl+C to stop.");
    var stop = new TaskCompletionSource();
    Console.CancelKeyPress += (_, pressed) =>
    {
        pressed.Cancel = true;
        stop.TrySetResult();
    };
    await Task.WhenAny(stop.Task, inbox.Completion);
    return;
}

await node.StartAsync(cancellationToken);
if (name == "transfers")
{
    await Transfers.RunAsync(node, TimeProvider.System, cancellationToken);
    return;
}

var ann = new AccountId("ann");
foreach (var id in new[] { ann, new AccountId("bob"), new AccountId("cat"), new AccountId("dee") })
{
    var account = node.Get(AccountMessage.Kind, id);
    account.Deposit(10m);
    var balance = (await account.GetBalanceAsync()).Require();
    Console.WriteLine($"{id.Name}: {balance.Amount}, held by {balance.HeldBy}");
}

Console.WriteLine(Describe((await node.Get(AccountMessage.Kind, ann).WithdrawAsync(1_000_000m)).Require()));

// Stored by the broker, so this one is handled even if no bank is running now.
await jetStream.PublishAsync($"{commands.SubjectPrefix}.{AccountMessage.Kind.EncodeKey(ann)}", AccountMessage.Kind.Encode(new Deposit(5m)), cancellationToken: cancellationToken);
Console.WriteLine("Published a durable deposit of 5 for ann.");

static string Describe(Withdrawal withdrawal) => withdrawal switch
{
    Withdrawn it => $"Withdrawn, {it.Left} left",
    InsufficientFunds it => $"Short by {it.Shortfall}",
};
