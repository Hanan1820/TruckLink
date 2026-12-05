
namespace TruckLink.Support.Services;






public class CrewPlanner
{
    public const int MAX = 4;

    public int RecommendedSize(double volume, bool withAssembly) =>
        Math.Min(MAX, Math.Max(1, (int)Math.Floor(volume / 3)) + (withAssembly ? 1 : 0));
}
