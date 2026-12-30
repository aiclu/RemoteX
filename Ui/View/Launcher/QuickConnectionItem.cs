using System;
using System.ComponentModel;
using _1RM.Utils;
using Newtonsoft.Json;

namespace _1RM.View.Launcher;

public class QuickConnectionItem
{
    public string Protocol { get; set; } = "";
    public string Host { get; set; } = "";
    [DefaultValue("")]
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public string Misc { get; set; } = "";

    private const string separator = "[:`*_^_*`:]";
    public void SetUserPassword(string username, string password, string privateKeyPath)
    {
        if (string.IsNullOrEmpty(username) && string.IsNullOrEmpty(password) && string.IsNullOrEmpty(privateKeyPath))
        {
            Misc = "";
            return;
        }
        Misc = UnSafeStringEncipher.EncryptOnce($"{username}{separator}{password}{separator}{privateKeyPath}{separator}{DateTime.Now.Millisecond}");
    }

    public (string username, string password, string privateKeyPath) GetUserPassword()
    {
        if (string.IsNullOrEmpty(Misc)) return ("", "", "");
        var userPwd = UnSafeStringEncipher.DecryptOrReturnOriginalString(Misc);
        var parts = userPwd.Split(new[] { separator }, StringSplitOptions.None);
        if (parts.Length == 4)
        {
            return (parts[0], parts[1], parts[2]);
        }
        return ("", "", "");
    }
}
