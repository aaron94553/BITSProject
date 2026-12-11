using System;
using Microsoft.Extensions.Configuration;

namespace BitsEFClasses
{
    // Reads the connection string from mySqlSettings.json so the password
    // is not hard-coded in BitsContext.cs (and not pushed to GitHub).
    public static class ConfigDB
    {
        public static string GetMySqlConnectionString()
        {
            string folder = AppContext.BaseDirectory;
            var builder = new ConfigurationBuilder()
                .SetBasePath(folder)
                .AddJsonFile("mySqlSettings.json", optional: false, reloadOnChange: true);

            string? connectionString = builder.Build().GetConnectionString("mySql");
            if (string.IsNullOrEmpty(connectionString))
                throw new InvalidOperationException("No \"mySql\" connection string found in mySqlSettings.json.");
            return connectionString;
        }
    }
}
