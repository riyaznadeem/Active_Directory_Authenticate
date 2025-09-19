using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.DirectoryServices.AccountManagement;
using System.DirectoryServices.Protocols;
using System.Net;
using System.Text;
using System.Text.Json;

class Program
{
    static IConfigurationRoot _configuration;
    static ILogger<Program> _logger;
    static async Task Main()
    {
        var services = new ServiceCollection();

        var builder = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")}.json", optional: true);

        _configuration = builder.Build();

        services.AddSingleton<IConfiguration>(_configuration);
        services.AddLogging(loggingBuilder =>
        {
            loggingBuilder.AddConfiguration(_configuration.GetSection("Logging"));
            loggingBuilder.AddConsole();
        });

        var serviceProvider = services.BuildServiceProvider();
        _logger = serviceProvider.GetRequiredService<ILogger<Program>>();

        _logger.LogInformation("🔧 App starting...");

        bool continueLogin = true;

        while (continueLogin)
        {
            Console.WriteLine("=== Login Options ===");
            Console.WriteLine("1. Active Directory Login");
            Console.WriteLine("2. Local Machine Login");
            Console.WriteLine("3. Automatic System Login");
            Console.WriteLine("4. Database Login");
            Console.WriteLine("5. Addition");
            Console.WriteLine("8. Create JSON");
            Console.Write("Select login option (1/2/3/4/5/8): ");
            var option = Console.ReadLine();

            switch (option)
            {
                case "1":
                    await PerformActiveDirectoryLogin();
                    break;
                case "2":
                    await PerformLocalMachineLogin();
                    break;
                case "3":
                    await PerformAutomaticSystemLogin();
                    break;
                case "4":
                    await PerformDatabaseSystemLogin();
                    break;
                case "5":
                    await Addition();
                    break;
                case "6":
                    _logger.LogInformation("👋 Exiting application.");
                    continueLogin = false;
                    break;
                case "7":
                    Factorial();
                    break; 
                case "8":
                    UserCreateJSON();
                    break;
                default:
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("❌ Invalid selection.");
                    _logger.LogWarning("Invalid login option selected.");
                    break;
            }
        }
        Console.ResetColor();
    }

    static async Task PerformActiveDirectoryLogin()
    {
        Console.WriteLine("=== Active Directory Login ===");
        Console.Write("Enter username: ");
        var username = Console.ReadLine();
        Console.Write("Enter password: ");
        var password = ReadPassword();

        string ldapServerIp = _configuration["LdapSettings:LdapServerIp"];
        string domain = _configuration["LdapSettings:Domain"];
        string userPrincipalName = $"{username}@{domain}";

        try
        {
            _logger.LogInformation("Attempting AD login for user: {User}", userPrincipalName);
            var identifier = new LdapDirectoryIdentifier(ldapServerIp);
            using var connection = new LdapConnection(identifier)
            {
                AuthType = AuthType.Basic,
                SessionOptions = { ProtocolVersion = 3 }
            };

            var credential = new NetworkCredential(userPrincipalName, password);
            connection.Bind(credential);

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("✅ Login successful!");
            _logger.LogInformation("✅ AD login successful for {User}", username);
            Console.ResetColor();
            await CallPostLoginApiAsync(username, password,2);
        }
        catch (LdapException ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"❌ LDAP error: {ex.Message}");
            _logger.LogError(ex, "LDAP error for user {User}", username);
            Console.ResetColor();
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"❌ Error: {ex.Message}");
            _logger.LogError(ex, "LDAP error for user {User}", username);
            Console.ResetColor();
        }
    }

    static async Task PerformLocalMachineLogin()
    {
        Console.WriteLine("=== Local Machine Login ===");
        Console.Write("Enter username: ");
        var username = Console.ReadLine();
        Console.Write("Enter password: ");
        var password = ReadPassword();

        if (AuthenticateWithSystem(username, password))
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\n✅ Login successful! Welcome, " + username);
            Console.WriteLine($"Machine: {Environment.MachineName}, User: {Environment.UserName}");
            await CallPostLoginApiAsync(username, password,1);
            Console.ResetColor();
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("\n❌ Invalid credentials.");
            Console.ResetColor();
        }
    }

    static async Task PerformAutomaticSystemLogin()
    {
        var username = Environment.UserName;
        Console.WriteLine($"Logging in as: {username}");
        Console.Write("Enter password: ");
        var password = ReadPassword();

        if (AuthenticateWithSystem(username, password))
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\n✅ Login successful! Welcome, " + username);
            Console.WriteLine($"Machine: {Environment.MachineName}, User: {Environment.UserName}");
            await CallPostLoginApiAsync(username, password,1);
            Console.ResetColor();
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("\n❌ Invalid credentials.");
            Console.ResetColor();
        }
    }

    static async Task PerformDatabaseSystemLogin()
    {
        Console.Write("Enter username: ");
        var username = Console.ReadLine();
        Console.Write("Enter password: ");
        var password = ReadPassword();

        if (username != null || password != null)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\n✅ Login successful! Welcome, " + username);
            Console.ResetColor();
            await CallPostLoginApiAsync(username, password,0);
            var user = new User
            {
                Username = Environment.UserName,
                DisplayName = Environment.MachineName ?? Environment.UserName,
                Role = "AD User",
            };
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("\n❌ Invalid credentials.");
            Console.ResetColor();
        }
    }

    static bool AuthenticateWithSystem(string username, string password)
    {
        using var context = new PrincipalContext(ContextType.Machine);
        return context.ValidateCredentials(username, password);
    }

    static string ReadPassword()
    {
        string password = string.Empty;
        ConsoleKey key;
        do
        {
            var keyInfo = Console.ReadKey(true);
            key = keyInfo.Key;

            if (key == ConsoleKey.Backspace && password.Length > 0)
            {
                password = password[0..^1];
                Console.Write("\b \b");
            }
            else if (!char.IsControl(keyInfo.KeyChar))
            {
                password += keyInfo.KeyChar;
                Console.Write("*");
            }
        } while (key != ConsoleKey.Enter);
        Console.WriteLine();
        return password;
    }

    static async Task CallPostLoginApiAsync(string username, string password,int authenticationType)
    {
        try
        {
            using var _client = new HttpClient();
            string apiUrl = _configuration["ApiSettings:AuthApiUrl"];
            var payload = new
            {
                username = username,
                password = password,
                authenticationType = authenticationType
            };
            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _client.PostAsync(apiUrl, content);

            if (response.IsSuccessStatusCode)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("🌐 Post-login API called successfully.");
                Console.ResetColor();
                var responseContent = await response.Content.ReadAsStringAsync();

                Console.WriteLine($"Status Code: {response.StatusCode}");
                Console.WriteLine("Response:", responseContent);
                Console.WriteLine(responseContent);
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"⚠️ API call failed: {response.StatusCode}");
                Console.ResetColor();
            }
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"❌ Error calling API: {ex.Message}");
            Console.ResetColor();
        }
    }

    static async Task Addition()
    {
        Console.WriteLine("=== Simple Addition Program ===");

        int num1, num2;

        // First number input with validation
        Console.Write("Enter the first number: ");
        while (!int.TryParse(Console.ReadLine(), out num1))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.Write("Invalid input. Please enter a valid integer: ");
            Console.ResetColor();
        }

        // Second number input with validation
        Console.Write("Enter the second number: ");
        while (!int.TryParse(Console.ReadLine(), out num2))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.Write("Invalid input. Please enter a valid integer: ");
            Console.ResetColor();
        }

        int sum = num1 + num2;

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"The sum of {num1} and {num2} is: {sum}");
        Console.ResetColor();
    }

    static void Factorial()
    {
        int Factorial(int n)
        {
            int result = 1;
            for (int i = 2; i <= n; i++)
                result *= i;
            return result;
        }
        Console.Write("Enter a number: ");
        int num = int.Parse(Console.ReadLine());
        Console.WriteLine($"Factorial of {num} is {Factorial(num)}");

    }

    static void UserCreateJSON()
    {
        string fileName = $"Users_List{DateTime.Now.Ticks}.json";
        string filePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), fileName);

        using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });

        writer.WriteStartArray();
        var rnd = new Random();
        for (int i = 1; i <= 676890; i++)
        {
            writer.WriteStartObject();
            writer.WriteString("SamAccountName", $"brombeer{i:D8}systems");
            writer.WriteString("Email", $"user{i:D8}@brombeersystems.com");
            writer.WriteString("DisplayName", $"User {i}Brom");
            writer.WriteString("Password", $"User{rnd.Next(1000, 9999)}brombeer");
            writer.WriteEndObject();

            // Optional: show progress every million
            if (i % 676890 == 0)
                Console.WriteLine($"Generated {i} users...");
        }

        writer.WriteEndArray();

        Console.WriteLine($"✅ File created: {filePath}");
    }

    public class ADUser
    {
        public string SamAccountName { get; set; }
        public string Email { get; set; }
        public string DisplayName { get; set; }
    }
    public class User
    {
        public string? Username { get; set; }
        public string? DisplayName { get; set; }
        public string? Role { get; set; }
    }
}
