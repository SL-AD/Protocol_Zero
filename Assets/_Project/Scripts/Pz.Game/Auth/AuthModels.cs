// 认证与云档案的传输结构：字段名与服务端 JSON 一一对应，JsonUtility 直接映射
// @trace PLAT-004
using System;

namespace Pz.Game
{
    [Serializable]
    public sealed class AccountInfo
    {
        public string id;
        public string type;
        public string value;
    }

    [Serializable]
    public sealed class AuthResponse
    {
        public bool ok;
        public string token;
        public int expiresIn;
        public AccountInfo account;
    }

    [Serializable]
    public sealed class ErrorResponse
    {
        public string detail;
    }

    [Serializable]
    public sealed class EmailCodeRequest
    {
        public string email;
    }

    [Serializable]
    public sealed class EmailVerifyRequest
    {
        public string email;
        public string code;
    }

    [Serializable]
    public sealed class GithubVerifyRequest
    {
        public string token;
    }

    [Serializable]
    public sealed class ProfileEnvelope
    {
        public bool ok;
        public bool exists;
        public PlayerProfile data;
    }

    [Serializable]
    public sealed class ProfilePutRequest
    {
        public PlayerProfile data;
    }

    /// <summary>
    /// 云档案：只放"跨设备该保持一致"的偏好与统计，不放局内状态（卡等级、血量）。
    /// 新增字段必须给默认值，否则旧档案反序列化后是 0。
    /// </summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        public int version = 1;
        public string displayName = "";
        public float fov = 70f;
        public float masterVolume = 0.8f;
        public int bestExtract;
        public long totalPlaySeconds;
        public string lastServer = "";
        public string updatedAt = "";
    }
}
