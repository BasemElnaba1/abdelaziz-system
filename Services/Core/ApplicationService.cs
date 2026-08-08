using System;
using System.Configuration;

namespace HossamFullAuth.Services.Core
{
    public static class ApplicationService
    {
        public static string ReadFromWebConfig(string nameValue)
        {
            string result = "";
            try
            {
                result = Encryption.Decrypt(System.Configuration.ConfigurationManager.AppSettings[nameValue],
                    Encryption.GenerateEncryptionKey());
            }

            catch (Exception)
            {
                // ignored
            }

            return result;
        }
    }
}