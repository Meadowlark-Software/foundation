namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Guesses where a thing is in the store, until someone says.</summary>
/// <remarks>Static: a pure function over words that cannot change.</remarks>
internal static class Sections
{
    // Looked at in this order, so that "frozen peas" are frozen, and "chicken stock" is no meat.
    private static readonly (Section Section, string[] Words)[] Known =
    [
        (Section.Frozen, ["frozen", "ice cream", "popsicle"]),
        (Section.Household, ["paper towel", "toilet paper", "soap", "detergent", "foil", "trash bag", "sponge", "shampoo", "toothpaste", "battery", "batteries", "napkin"]),
        (Section.Pantry, ["stock", "broth", "canned", "sauce", "peanut butter", "black pepper", "powder"]),
        (Section.Produce, ["onion", "garlic", "tomato", "potato", "lettuce", "spinach", "kale", "carrot", "celery", "pepper", "cucumber", "broccoli", "mushroom", "zucchini", "avocado", "apple", "banana", "berry", "berries", "grape", "orange", "lemon", "lime", "cilantro", "parsley", "basil", "ginger", "herb", "salad"]),
        (Section.Bakery, ["bread", "bagel", "bun", "tortilla", "baguette", "pita", "muffin"]),
        (Section.Meat, ["chicken", "beef", "pork", "turkey", "bacon", "sausage", "ham", "steak", "fish", "salmon", "shrimp", "tuna steak"]),
        (Section.Dairy, ["milk", "cheese", "butter", "yogurt", "cream", "egg", "parmesan", "mozzarella", "cheddar", "feta"]),
        (Section.Pantry, ["pasta", "spaghetti", "rice", "flour", "sugar", "salt", "oil", "vinegar", "bean", "lentil", "cereal", "oats", "coffee", "tea", "spice", "honey", "cracker", "chips", "nuts", "tuna"]),
    ];

    public static Section Guess(string name)
    {
        var padded = $" {name}";
        return Known.Where(each => each.Words.Any(word => padded.Contains($" {word}", StringComparison.OrdinalIgnoreCase)))
            .Select(each => each.Section)
            .DefaultIfEmpty(Section.Other)
            .First();
    }
}
