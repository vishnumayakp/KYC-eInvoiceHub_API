using System.Security.Cryptography;

namespace KYC_eInvoiceHub.Business.Common
{
    public static class PasswordGenerator
    {
        private const string Uppercase = "ABCDEFGHJKLMNPQRSTUVWXYZ"; // No 'I', 'O'
        private const string Lowercase = "abcdefghjkmnpqrstuvwxyz";  // No 'l', 'o'
        private const string Digits = "23456789";                  // No '0', '1'
        private const string Symbols = "@#$%&*";
        private const string AllAllowed = Uppercase + Lowercase + Digits + Symbols;

        public static string GenerateTemporaryPassword(int length = 8)
        {
            if (length < 4) length = 8;

            var chars = new char[length];
            chars[0] = Uppercase[RandomNumberGenerator.GetInt32(Uppercase.Length)];
            chars[1] = Lowercase[RandomNumberGenerator.GetInt32(Lowercase.Length)];
            chars[2] = Digits[RandomNumberGenerator.GetInt32(Digits.Length)];
            chars[3] = Symbols[RandomNumberGenerator.GetInt32(Symbols.Length)];

            for (int i = 4; i < length; i++)
            {
                chars[i] = AllAllowed[RandomNumberGenerator.GetInt32(AllAllowed.Length)];
            }

            // Fisher-Yates shuffle
            for (int i = length - 1; i > 0; i--)
            {
                int j = RandomNumberGenerator.GetInt32(i + 1);
                (chars[i], chars[j]) = (chars[j], chars[i]);
            }

            return new string(chars);
        }
    }
}
