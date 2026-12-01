using KYC_eInvoiceHub.Business.Common;

namespace KYC_eInvoiceHub.Tests
{
    public class PasswordGeneratorTests
    {
        private static readonly char[] AmbiguousChars = { '0', 'O', '1', 'l', 'I' };

        [Fact]
        public void GenerateTemporaryPassword_Is8Chars_NoAmbiguousChars_MeetsComplexity_AndUniqueOver1000()
        {
            var generated = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < 1000; i++)
            {
                var pwd = PasswordGenerator.GenerateTemporaryPassword();
                Assert.Equal(8, pwd.Length);
                Assert.DoesNotContain(pwd, c => AmbiguousChars.Contains(c));
                Assert.Contains(pwd, char.IsUpper);
                Assert.Contains(pwd, char.IsLower);
                Assert.Contains(pwd, char.IsDigit);
                Assert.Contains(pwd, c => "@#$%&*".Contains(c));
                generated.Add(pwd);
            }

            Assert.Equal(1000, generated.Count);
        }
    }
}
