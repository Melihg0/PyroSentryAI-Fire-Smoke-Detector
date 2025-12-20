using System.Globalization;

namespace PyroSentryAI.Services.Configuration
{
    /// <summary>
    /// Utilities for parsing user input with cultural considerations.
    /// </summary>
    public static class InputParser
    {
        /// <summary>
        /// Normalizes and parses a decimal input string, handling both comma and period as decimal separator.
        /// Useful for Turkish locale where users naturally type comma for decimal separator.
        /// </summary>
        /// <param name="input">Input string to parse</param>
        /// <param name="result">Parsed decimal value if successful</param>
        /// <returns>True if parsing succeeded, false otherwise</returns>
        public static bool TryParseDecimalInvariant(string? input, out decimal result)
        {
            result = 0;

            if (string.IsNullOrWhiteSpace(input))
            {
                return false;
            }

            // Normalize decimal separator (Turkish users may input comma)
            string normalized = input.Replace(',', '.');

            return decimal.TryParse(
                normalized,
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out result);
        }
    }
}
