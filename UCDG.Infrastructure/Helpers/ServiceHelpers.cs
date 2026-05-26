
namespace UCDG.Infrastructure.Helpers
{
    public static class ServiceHelpers
    {
        public static decimal SafeToDecimal(string input)
        {
            return decimal.TryParse(input,
                                    System.Globalization.NumberStyles.Any,
                                    System.Globalization.CultureInfo.InvariantCulture,
                                    out var result)
                   ? result
                   : 0m;
        }
    }
}
