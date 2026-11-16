using System.Text;

namespace WhoCarried.Tests.Referee;

/// <param name="Protection">A teammate's buff on this player: 1 = none, 0.5 like Guarded, 0 like Covered.</param>
/// <param name="KeepsBlock">Block isn't cleared between rounds (Barricade-like).</param>
public sealed record SimPlayer(string Name, int Hp, int Block, decimal Protection = 1m, bool Vulnerable = false, bool KeepsBlock = false);

/// <param name="StrengthRemoved">Strength players took off it, in force every round.</param>
/// <param name="Strength">Its own Strength, before that.</param>
public sealed record SimEnemy(string Name, bool Weak = false, int StrengthRemoved = 0, int Strength = 0);

/// <summary>Enemy and Victim are zero-based indexes into the scenario's lists.</summary>
public sealed record SimAttack(int Enemy, int Victim, int Base, int Hits);

/// <param name="BlockGained">Per player, gained after this round's attacks (after block is cleared).</param>
/// <param name="MidTurn">Block gained during the round, each after one attack's hits.</param>
public sealed record SimRound(IReadOnlyList<SimAttack> Attacks, IReadOnlyList<int> BlockGained, IReadOnlyList<SimMidGain>? MidTurn = null);

/// <summary>Block a player gains during an enemy turn, after the round's attack number <paramref name="AfterAttack"/> (zero-based).</summary>
public sealed record SimMidGain(int AfterAttack, int Player, int Amount);

public sealed record Scenario(IReadOnlyList<SimPlayer> Players, IReadOnlyList<SimEnemy> Enemies, IReadOnlyList<SimRound> Rounds)
{
    /// <summary>The fight in plain words, one line per player, enemy and attack.</summary>
    public string Describe()
    {
        var text = new StringBuilder();
        foreach (SimPlayer player in Players)
        {
            text.AppendLine($"{player.Name} has {player.Hp} HP, {player.Block} block.");
            if (player.Protection != 1m) text.AppendLine($"{player.Name} has a teammate's buff (x{player.Protection}).");
            if (player.Vulnerable) text.AppendLine($"{player.Name} is Vulnerable.");
            if (player.KeepsBlock) text.AppendLine($"{player.Name} keeps block between rounds.");
        }
        foreach (SimEnemy enemy in Enemies)
        {
            if (enemy.Strength != 0) text.AppendLine($"{enemy.Name} has {enemy.Strength} Strength.");
            if (enemy.Weak) text.AppendLine($"{enemy.Name} is Weak.");
            if (enemy.StrengthRemoved != 0) text.AppendLine($"{enemy.Name} lost {enemy.StrengthRemoved} Strength.");
        }
        for (int r = 0; r < Rounds.Count; r++)
        {
            for (int a = 0; a < Rounds[r].Attacks.Count; a++)
            {
                SimAttack attack = Rounds[r].Attacks[a];
                string times = attack.Hits switch { 1 => "once", 2 => "twice", _ => $"{attack.Hits} times" };
                text.AppendLine($"Round {r + 1}: {Enemies[attack.Enemy].Name} hits {Players[attack.Victim].Name} for {attack.Base}, {times}.");
                foreach (SimMidGain gain in Rounds[r].MidTurn ?? Array.Empty<SimMidGain>())
                    if (gain.AfterAttack == a)
                        text.AppendLine($"After {Enemies[attack.Enemy].Name}'s attack: {Players[gain.Player].Name} gains {gain.Amount} block.");
            }
            for (int p = 0; p < Rounds[r].BlockGained.Count; p++)
                if (Rounds[r].BlockGained[p] > 0)
                    text.AppendLine($"After round {r + 1}: {Players[p].Name} gains {Rounds[r].BlockGained[p]} block.");
        }
        return text.ToString();
    }
}
