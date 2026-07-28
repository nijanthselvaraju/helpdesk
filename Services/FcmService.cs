using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;

namespace TicketingSystem.API.Services;

public class FcmService
{
    public FcmService()
    {
        if (FirebaseApp.DefaultInstance == null)
        {
            // Find firebase-adminsdk.json relative to the executing assembly
            // Find firebase-adminsdk.json relative to the executing assembly
            var basePath = AppDomain.CurrentDomain.BaseDirectory;
            var jsonPath = Path.Combine(basePath, "firebase-adminsdk.json");

            // Fallback to project root
            if (!File.Exists(jsonPath))
            {
                jsonPath = Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "firebase-adminsdk.json");
            }

            // Fallback to SecureKeys folder
            if (!File.Exists(jsonPath))
            {
                jsonPath = Environment.GetEnvironmentVariable("FIREBASE_KEY_PATH")
                           ?? @"D:\SecureKeys\firebase-adminsdk.json";
            }

            if (!File.Exists(jsonPath))
                throw new FileNotFoundException($"firebase-adminsdk.json not found at: {jsonPath}");

            Console.WriteLine($"Firebase JSON path: {jsonPath}");
            Console.WriteLine($"File exists: {File.Exists(jsonPath)}");

            FirebaseApp.Create(new AppOptions
            {
                Credential = GoogleCredential.FromFile(jsonPath)
            });
        }
    }

    public async Task SendNotificationAsync(string fcmToken, string title, string body, int ticketId)
    {
        try
        {
            var message = new Message
            {
                Token = fcmToken,  // Keep this for now, Fid is for app instances
                Notification = new Notification
                {
                    Title = title,
                    Body = body
                },
                Data = new Dictionary<string, string>
    {
        { "ticketId", ticketId.ToString() },
        { "type", "ticket_update" }
    },
                Android = new AndroidConfig
                {
                    Priority = Priority.High,
                    DirectBootOk = true,
                    Notification = new AndroidNotification
                    {
                        Sound = "default",
                        Priority = NotificationPriority.HIGH,
                        ChannelId = "ticket_notifications"  // Add this!
                    }
                }
            };

            var result = await FirebaseMessaging.DefaultInstance.SendAsync(message);
            Console.WriteLine($"FCM sent: {result}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FCM error: {ex.Message}");
        }
    }

    public async Task SendToMultipleAsync(List<string> tokens, string title, string body, int ticketId)
    {
        foreach (var token in tokens.Where(t => !string.IsNullOrEmpty(t)))
        {
            await SendNotificationAsync(token, title, body, ticketId);
        }
    }
}
