// 票据持久化：只存 JWT 与账号标识；GitHub PAT 只在登录那一次进内存，绝不落盘
// @trace PLAT-004
using System;
using UnityEngine;

namespace Pz.Game
{
    public static class AuthSession
    {
        public const string DefaultBaseUrl = "http://127.0.0.1:8787";

        private const string K_Token = "pz.auth.token";
        private const string K_Exp = "pz.auth.exp";
        private const string K_Type = "pz.auth.type";
        private const string K_Value = "pz.auth.value";
        private const string K_Id = "pz.auth.id";
        private const string K_Base = "pz.auth.base";
        private const string K_Email = "pz.auth.email";

        public static string Token = "";
        public static long ExpiresAt;
        public static string AccountType = "";
        public static string AccountValue = "";
        public static string AccountId = "";
        public static string BaseUrl = DefaultBaseUrl;

        public static string LastEmail
        {
            get { return PlayerPrefs.GetString(K_Email, ""); }
            set { PlayerPrefs.SetString(K_Email, value); PlayerPrefs.Save(); }
        }

        public static bool HasToken
        {
            get { return !string.IsNullOrEmpty(Token) && ExpiresAt > Now(); }
        }

        public static long Now()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        public static void Load()
        {
            Token = PlayerPrefs.GetString(K_Token, "");
            long exp;
            ExpiresAt = long.TryParse(PlayerPrefs.GetString(K_Exp, "0"), out exp) ? exp : 0L;
            AccountType = PlayerPrefs.GetString(K_Type, "");
            AccountValue = PlayerPrefs.GetString(K_Value, "");
            AccountId = PlayerPrefs.GetString(K_Id, "");
            var b = PlayerPrefs.GetString(K_Base, DefaultBaseUrl);
            BaseUrl = string.IsNullOrEmpty(b) ? DefaultBaseUrl : b;
        }

        public static void Save()
        {
            PlayerPrefs.SetString(K_Token, Token ?? "");
            PlayerPrefs.SetString(K_Exp, ExpiresAt.ToString());
            PlayerPrefs.SetString(K_Type, AccountType ?? "");
            PlayerPrefs.SetString(K_Value, AccountValue ?? "");
            PlayerPrefs.SetString(K_Id, AccountId ?? "");
            PlayerPrefs.SetString(K_Base, BaseUrl ?? DefaultBaseUrl);
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            Token = "";
            ExpiresAt = 0L;
            AccountType = "";
            AccountValue = "";
            AccountId = "";
            Save();
        }
    }
}
