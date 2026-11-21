namespace WhoCarried.Core;

public static class AmplifierParts
{
    private const decimal Tolerance = 0.0001m;

    public static (decimal Debuff, decimal Hitter, decimal Debilitate)? Vulnerable(decimal baseMultiplier, decimal afterHitter,
        decimal afterDebilitate, decimal gameMultiplier)
    {
        if (Math.Abs(afterDebilitate - gameMultiplier) > Tolerance || baseMultiplier <= 1m) return null;
        return (baseMultiplier - 1m, Math.Max(0m, afterHitter - baseMultiplier), Math.Max(0m, afterDebilitate - afterHitter));
    }

    public static (decimal Debuff, decimal Victim, decimal Debilitate)? Weak(decimal baseMultiplier, decimal afterVictim,
        decimal afterDebilitate, decimal gameMultiplier)
    {
        if (Math.Abs(afterDebilitate - gameMultiplier) > Tolerance || baseMultiplier >= 1m) return null;
        return (1m - baseMultiplier, Math.Max(0m, baseMultiplier - afterVictim), Math.Max(0m, afterVictim - afterDebilitate));
    }
}
