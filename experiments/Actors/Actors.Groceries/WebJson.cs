using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>How the page's requests and what it shows are written.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AddRequest))]
[JsonSerializable(typeof(TickRequest))]
[JsonSerializable(typeof(RemoveRequest))]
[JsonSerializable(typeof(ShelveRequest))]
[JsonSerializable(typeof(PlanRequest))]
[JsonSerializable(typeof(MoveRequest))]
[JsonSerializable(typeof(MealRequest))]
[JsonSerializable(typeof(GroceryView))]
[JsonSerializable(typeof(WeekState))]
[JsonSerializable(typeof(CookbookState))]
[JsonSerializable(typeof(HabitsState))]
internal sealed partial class WebJson : JsonSerializerContext;
