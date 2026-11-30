using System.Numerics;
using System.Text.RegularExpressions;

namespace KYC_eInvoiceHub.Business.Validation
{
    /// <summary>
    /// Single source-of-truth for all field-level validation rules and normalizers.
    /// All methods are pure functions – no side effects.
    /// </summary>
    public static partial class ValidationRules
    {
        // ── Feature constants ────────────────────────────────────────────────
        /// <summary>When true, "N/A" is accepted as an IBAN value only if AccountNumber is filled.</summary>
        public const bool AllowIbanNotAvailable = true;
        /// <summary>When false, an already-expired Licence Expiry Date is an error.</summary>
        public const bool AllowExpiredLicence = false;

        // ── Compiled regexes ─────────────────────────────────────────────────
        [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.IgnoreCase)]
        private static partial Regex EmailRegex();

        [GeneratedRegex(@"^\+?[\d\s\-]{7,20}$")]
        private static partial Regex PhoneRegex();

        [GeneratedRegex(@"^\d{15}$")]
        private static partial Regex TrnRegex();

        [GeneratedRegex(@"^[A-Z0-9]{15,34}$")]
        private static partial Regex IbanBodyRegex();

        [GeneratedRegex(@"^AE\d{21}$")]
        private static partial Regex AeIbanRegex();

        [GeneratedRegex(@"^[A-Z]{4}[A-Z]{2}[A-Z0-9]{2}([A-Z0-9]{3})?$")]
        private static partial Regex SwiftRegex();

        [GeneratedRegex(@"\s+")]
        private static partial Regex MultiWhitespaceRegex();

        // ── Normalization helpers ────────────────────────────────────────────
        public static string NormalizeIban(string? raw) =>
            string.IsNullOrWhiteSpace(raw) ? string.Empty : raw.Replace(" ", "").Trim().ToUpperInvariant();

        public static string NormalizeSwift(string? raw) =>
            string.IsNullOrWhiteSpace(raw) ? string.Empty : raw.Replace(" ", "").Trim().ToUpperInvariant();

        public static string NormalizeEmail(string? raw) =>
            string.IsNullOrWhiteSpace(raw) ? string.Empty : raw.Trim().ToLowerInvariant();

        public static string NormalizePhone(string? raw) =>
            string.IsNullOrWhiteSpace(raw) ? string.Empty : MultiWhitespaceRegex().Replace(raw.Trim(), " ");

        // ── Email ─────────────────────────────────────────────────────────────
        public static string? ValidateEmail(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Email address is required.";
            var v = value.Trim();
            if (v.Length > 200) return "Email address cannot exceed 200 characters.";
            if (v.Any(char.IsControl)) return "Email address must not contain control characters.";
            if (!EmailRegex().IsMatch(v)) return "Email address format is invalid.";
            return null;
        }

        // ── Phone ─────────────────────────────────────────────────────────────
        public static string? ValidatePhone(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Phone number is required.";
            var v = value.Trim();
            if (v.Length < 7 || v.Length > 20) return "Phone number must be between 7 and 20 characters.";
            if (!PhoneRegex().IsMatch(v) || !v.Any(char.IsDigit))
                return "Phone number format is invalid (digits, spaces, hyphens, optional leading +).";
            return null;
        }

        // ── Website ───────────────────────────────────────────────────────────
        public static string? ValidateWebsite(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Website URL is required.";
            var v = value.Trim();
            if (v.Length > 250) return "Website URL cannot exceed 250 characters.";
            if (!Uri.TryCreate(v, UriKind.Absolute, out var uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https") ||
                string.IsNullOrWhiteSpace(uri.Host) ||
                !uri.Host.Contains('.'))
                return "Website must be a valid http or https URL.";
            return null;
        }

        // ── UAE TRN ───────────────────────────────────────────────────────────
        public static string? ValidateTrn(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null; // optional unless VAT-registered
            if (value.Any(char.IsWhiteSpace)) return "UAE TRN must be 15 digits.";
            if (!TrnRegex().IsMatch(value)) return "UAE TRN must be 15 digits.";
            return null;
        }

        public static string? ValidateTrnRequired(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "UAE TRN is required when VAT registered.";
            return ValidateTrn(value);
        }

        // ── IBAN ──────────────────────────────────────────────────────────────
        public static string? ValidateIban(string? rawValue, string? bankCountry, string? accountNumber)
        {
            if (string.IsNullOrWhiteSpace(rawValue)) return "IBAN is required.";
            var v = NormalizeIban(rawValue);

            if (AllowIbanNotAvailable && v == "N/A")
            {
                if (string.IsNullOrWhiteSpace(accountNumber))
                    return "IBAN can only be 'N/A' when an Account Number is provided.";
                return null;
            }

            if (!IbanBodyRegex().IsMatch(v))
                return "IBAN must be 15 to 34 alphanumeric characters (spaces are stripped).";

            var countryUpper = bankCountry?.Trim().ToUpperInvariant();
            if (countryUpper == "AE" || countryUpper == "UNITED ARAB EMIRATES" || countryUpper == "UAE")
            {
                if (!AeIbanRegex().IsMatch(v))
                    return "UAE IBAN must start with 'AE' followed by 21 digits (23 characters total).";
            }

            if (!PassesIsoMod97(v))
                return "IBAN checksum is invalid (ISO 7064 MOD-97-10).";

            return null;
        }

        public static bool PassesIsoMod97(string iban)
        {
            if (string.IsNullOrWhiteSpace(iban) || iban.Length < 15 || iban.Length > 34) return false;
            var rearranged = iban[4..] + iban[..4];
            var digits = string.Concat(rearranged.Select(c =>
                char.IsLetter(c) ? (char.ToUpperInvariant(c) - 'A' + 10).ToString() : c.ToString()));
            try
            {
                var number = BigInteger.Parse(digits);
                return number % 97 == 1;
            }
            catch
            {
                return false;
            }
        }

        // ── SWIFT / BIC ───────────────────────────────────────────────────────
        public static string? ValidateSwift(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "SWIFT/BIC code is required.";
            var v = NormalizeSwift(value);
            if (!SwiftRegex().IsMatch(v))
                return "SWIFT/BIC must be 8 or 11 characters: 4 letters (bank) + 2 letters (country) + 2 alphanumeric (location) + optional 3 alphanumeric (branch).";
            return null;
        }

        // ── ISO 3166-1 alpha-2 Country Code ───────────────────────────────────
        public static string? ValidateCountryCode(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Country code is required.";
            var v = value.Trim().ToUpperInvariant();
            if (!Iso3166Alpha2.Contains(v))
                return $"'{v}' is not a recognised ISO 3166-1 alpha-2 country code.";
            return null;
        }

        // ── ISO 4217 Currency ─────────────────────────────────────────────────
        public static string? ValidateCurrency(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Currency is required.";
            var v = value.Trim().ToUpperInvariant();
            if (!Iso4217.Contains(v))
                return $"'{v}' is not a recognised ISO 4217 currency code.";
            return null;
        }

        // ── Dates ─────────────────────────────────────────────────────────────
        public static string? ValidateLicenceIssueDate(DateTime? value)
        {
            if (!value.HasValue || value.Value == default) return "Licence Issue Date is required.";
            if (value.Value.Date > DateTime.UtcNow.Date) return "Licence Issue Date cannot be in the future.";
            return null;
        }

        public static string? ValidateLicenceExpiryDate(DateTime? issue, DateTime? expiry)
        {
            if (!expiry.HasValue || expiry.Value == default) return "Licence Expiry Date is required.";
            if (issue.HasValue && expiry.Value.Date <= issue.Value.Date)
                return "Licence Expiry Date must be strictly after Licence Issue Date.";
            if (!AllowExpiredLicence && expiry.Value.Date < DateTime.UtcNow.Date)
                return "Licence Expiry Date has already passed. The licence is expired.";
            return null;
        }

        public static string? ValidateDeclarationDate(DateTime? value)
        {
            if (!value.HasValue || value.Value == default) return "Declaration Date is required.";
            if (value.Value.Date > DateTime.UtcNow.Date) return "Declaration Date cannot be in the future.";
            return null;
        }

        // ── Expected Annual Transaction Value ─────────────────────────────────
        public static string? ValidateTransactionValue(decimal value)
        {
            if (value < 0) return "Expected Annual Transaction Value must be non-negative.";
            if (value > 999_999_999_999.99m) return "Expected Annual Transaction Value cannot exceed 999,999,999,999.99.";
            if (decimal.Round(value, 2) != value) return "Expected Annual Transaction Value cannot have more than 2 decimal places.";
            return null;
        }

        // ── Free text / name ──────────────────────────────────────────────────
        public static string? ValidateFreeText(string? value, string fieldName, int maxLength, bool required = true)
        {
            if (string.IsNullOrWhiteSpace(value))
                return required ? $"{fieldName} is required." : null;
            var v = value.Trim();
            if (v.Length > maxLength) return $"{fieldName} cannot exceed {maxLength} characters.";
            if (v.Any(c => char.IsControl(c))) return $"{fieldName} must not contain control characters.";
            return null;
        }

        // ── ISO code lists ────────────────────────────────────────────────────
        public static readonly HashSet<string> Iso3166Alpha2 = new(StringComparer.OrdinalIgnoreCase)
        {
            "AF","AX","AL","DZ","AS","AD","AO","AI","AQ","AG","AR","AM","AW","AU","AT","AZ",
            "BS","BH","BD","BB","BY","BE","BZ","BJ","BM","BT","BO","BQ","BA","BW","BV","BR",
            "IO","BN","BG","BF","BI","CV","KH","CM","CA","KY","CF","TD","CL","CN","CX","CC",
            "CO","KM","CG","CD","CK","CR","CI","HR","CU","CW","CY","CZ","DK","DJ","DM","DO",
            "EC","EG","SV","GQ","ER","EE","SZ","ET","FK","FO","FJ","FI","FR","GF","PF","TF",
            "GA","GM","GE","DE","GH","GI","GR","GL","GD","GP","GU","GT","GG","GN","GW","GY",
            "HT","HM","VA","HN","HK","HU","IS","IN","ID","IR","IQ","IE","IM","IL","IT","JM",
            "JP","JE","JO","KZ","KE","KI","KP","KR","KW","KG","LA","LV","LB","LS","LR","LY",
            "LI","LT","LU","MO","MG","MW","MY","MV","ML","MT","MH","MQ","MR","MU","YT","MX",
            "FM","MD","MC","MN","ME","MS","MA","MZ","MM","NA","NR","NP","NL","NC","NZ","NI",
            "NE","NG","NU","NF","MK","MP","NO","OM","PK","PW","PS","PA","PG","PY","PE","PH",
            "PN","PL","PT","PR","QA","RE","RO","RU","RW","BL","SH","KN","LC","MF","PM","VC",
            "WS","SM","ST","SA","SN","RS","SC","SL","SG","SX","SK","SI","SB","SO","ZA","GS",
            "SS","ES","LK","SD","SR","SJ","SE","CH","SY","TW","TJ","TZ","TH","TL","TG","TK",
            "TO","TT","TN","TR","TM","TC","TV","UG","UA","AE","GB","US","UM","UY","UZ","VU",
            "VE","VN","VG","VI","WF","EH","YE","ZM","ZW"
        };

        public static readonly HashSet<string> Iso4217 = new(StringComparer.OrdinalIgnoreCase)
        {
            "AED","AFN","ALL","AMD","ANG","AOA","ARS","AUD","AWG","AZN",
            "BAM","BBD","BDT","BGN","BHD","BMD","BND","BOB","BRL","BSD",
            "BTN","BWP","BYN","BZD","CAD","CDF","CHF","CLP","CNY","COP",
            "CRC","CUP","CVE","CZK","DJF","DKK","DOP","DZD","EGP","ERN",
            "ETB","EUR","FJD","GBP","GEL","GHS","GMD","GNF","GTQ","GYD",
            "HKD","HNL","HRK","HTG","HUF","IDR","ILS","INR","IQD","IRR",
            "ISK","JMD","JOD","JPY","KES","KGS","KHR","KMF","KPW","KRW",
            "KWD","KYD","KZT","LAK","LBP","LKR","LRD","LSL","LYD","MAD",
            "MDL","MGA","MKD","MMK","MNT","MOP","MRU","MUR","MVR","MWK",
            "MXN","MYR","MZN","NAD","NGN","NIO","NOK","NPR","NZD","OMR",
            "PAB","PEN","PGK","PHP","PKR","PLN","PYG","QAR","RON","RSD",
            "RUB","RWF","SAR","SBD","SCR","SDG","SEK","SGD","SHP","SLL",
            "SOS","SRD","SSP","STN","SYP","SZL","THB","TJS","TMT","TND",
            "TOP","TRY","TTD","TWD","TZS","UAH","UGX","USD","UYU","UZS",
            "VES","VND","VUV","WST","XAF","XCD","XOF","XPF","YER","ZAR",
            "ZMW","ZWL"
        };
    }
}
