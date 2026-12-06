using System.Collections.Generic;
using Godot;

namespace DisposableHeroes.Core;

/// <summary>Generated soldier names. Placeholder until the persistent roster arrives.</summary>
public static class NameGenerator
{
    private static readonly string[] Surnames =
    {
        "Kowalski", "Rodriguez", "Okafor", "Lindqvist", "Brannigan", "Novak", "Tanaka", "Moreau",
        "Haddock", "Petrov", "Duarte", "Fitzgerald", "Mbeki", "Sorensen", "Castellano", "Wojcik",
        "McAllister", "Ivanova", "Brandt", "Achebe", "Kaminski", "Delgado", "Hughes", "Nakamura",
        "O'Rourke", "Varga", "Bishop", "Santos", "Krause", "Abernathy", "Quinn", "Mendez"
    };

    /// <summary>Returns <paramref name="count"/> distinct surnames.</summary>
    public static List<string> Pick(int count)
    {
        var pool = new List<string>(Surnames);
        var result = new List<string>(count);
        for (int i = 0; i < count && pool.Count > 0; i++)
        {
            int idx = (int)(GD.Randi() % (uint)pool.Count);
            result.Add(pool[idx]);
            pool.RemoveAt(idx);
        }
        return result;
    }
}
