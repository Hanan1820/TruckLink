
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TruckLink.Models;

namespace TruckLink.Support.Services;







public class MeasurementService
{
    
    private static readonly Dictionary<int, double[][]> PROFILES = new()
    {
        [1] = new[] { new double[] { 120, 300 }, new double[] { 55, 220 }, new double[] { 60, 200 }, new double[] { 24, 50 } },   
        [2] = new[] { new double[] { 55, 95 }, new double[] { 30, 80 }, new double[] { 60, 180 }, new double[] { 90, 230 } },     
        [3] = new[] { new double[] { 30, 60 }, new double[] { 25, 40 }, new double[] { 20, 40 }, new double[] { 120, 280 } },     
        [4] = new[] { new double[] { 40, 120 }, new double[] { 30, 70 }, new double[] { 30, 110 }, new double[] { 28, 105 } },    
        [5] = new[] { new double[] { 50, 120 }, new double[] { 40, 80 }, new double[] { 60, 180 }, new double[] { 150, 700 } },   
    };

    
    private static readonly Dictionary<string, int> BY_VEHICLE_TYPE = new()
    {
        ["Small Pickup"] = 4, ["Medium Truck"] = 1, ["Large Freight"] = 5, ["Temp-Controlled"] = 3,
    };

    public const int MIN_CONFIDENCE = 80;
    public const int MAX_CONFIDENCE = 96;

    private static double R(double v, int d = 0) => Math.Round(v, d, MidpointRounding.AwayFromZero);

    
    
    public Item Measure(Item item, List<string> photoHashes)
    {
        photoHashes = photoHashes.OrderBy(h => h, StringComparer.Ordinal).ToList();
        var seed = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("|", photoHashes) + "|" + item.CategoryId))).ToLowerInvariant();
        
        double F(int n) => (double)long.Parse(seed.Substring(n * 8, 8), NumberStyles.HexNumber) / 0xFFFFFFFFL;

        var p = Profile(item);
        double Pick(double[] range, double x) => range[0] + x * (range[1] - range[0]);
        double Round5(double v) => Math.Max(5, R(v / 5) * 5);

        
        var width = Round5(Pick(p[1], F(1)));
        var length = Round5(Pick(p[0], F(0)));
        (length, width) = (Math.Max(length, width), Math.Min(length, width));
        var height = Round5(Pick(p[2], F(2)));

        Totals(item, length, width, height, null, Pick(p[3], F(3)));
        item.AiConfidenceScore = (int)R(MIN_CONFIDENCE + F(4) * (MAX_CONFIDENCE - MIN_CONFIDENCE));
        item.MeasuredAt = DateTime.Now;
        return item;
    }

    
    public Item Correct(Item item, double length, double width, double height, double weight)
    {
        Totals(item, length, width, height, weight);
        return item;
    }

    
    private static void Totals(Item item, double length, double width, double height, double? weight, double? density = null)
    {
        var qty = Math.Max(1, item.Quantity);
        var volume = Math.Max(0.01, R(length * width * height / 1_000_000 * qty, 2));
        item.EstimatedLengthCm = (decimal)length;
        item.EstimatedWidthCm = (decimal)width;
        item.EstimatedHeightCm = (decimal)height;
        item.EstimatedVolumeM3 = (decimal)volume;
        item.EstimatedWeightKg = (decimal)(weight ?? Math.Max(1, R(volume * density!.Value)));
    }

    private static double[][] Profile(Item item)
    {
        var key = PROFILES.ContainsKey(item.CategoryId)
            ? item.CategoryId
            : (item.Category?.RecommendedVehicleType is { } t && BY_VEHICLE_TYPE.TryGetValue(t, out var k) ? k : 4);
        return PROFILES[key];
    }
}
