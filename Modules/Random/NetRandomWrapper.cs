using System;

namespace BHR;

public class NetRandomWrapper(Random instance) : IRandom
{
    public Random Wrapping { get; private set; } = instance;

    public NetRandomWrapper() : this(new Random((int)DateTime.UtcNow.Ticks))
    { }

    public NetRandomWrapper(int seed) : this(new Random(seed))
    { }

    public int Next(int minValue, int maxValue) => Wrapping.Next(minValue, maxValue);
    public int Next(int maxValue) => Wrapping.Next(maxValue);
    public int Next() => Wrapping.Next();
}
