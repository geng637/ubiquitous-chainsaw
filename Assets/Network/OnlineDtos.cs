using System;
using System.Collections.Generic;

[Serializable]
public class UserDto
{
    public long id;
    public string username;
    public string nickname;
}

[Serializable]
public class AuthResponse
{
    public string token;
    public UserDto user;
}

[Serializable]
public class ErrorResponse
{
    public string message;
}

[Serializable]
public class StartRunRequest
{
    public string gameVersion;
    public string characterId;
    public int ascension;
}

[Serializable]
public class StartRunResponse
{
    public string runId;
    public int seed;
    public long startedAtMs;
    public string seasonId;
}

[Serializable]
public class FinishRunRequest
{
    public string result;
    public int floorReached;
    public bool bossDefeated;
}

[Serializable]
public class FinishRunResponse
{
    public string runId;
    public long durationMs;
    public bool ranked;
}

[Serializable]
public class TimeLeaderboardRow
{
    public int rank;
    public string nickname;
    public long durationMs;
    public string characterId;
    public int ascension;
    public long finishedAtMs;
}

[Serializable]
public class TimeLeaderboardResponse
{
    public string seasonId;
    public int page;
    public int size;
    public List<TimeLeaderboardRow> rows = new List<TimeLeaderboardRow>();
}

[Serializable]
public class EndlessScoreRequest
{
    public int score;
}

[Serializable]
public class EndlessScoreResponse
{
    public bool updated;
    public int bestScore;
}

[Serializable]
public class EndlessLeaderboardRow
{
    public int rank;
    public string nickname;
    public int score;
    public long achievedAtMs;
}

[Serializable]
public class EndlessLeaderboardResponse
{
    public int page;
    public int size;
    public List<EndlessLeaderboardRow> rows = new List<EndlessLeaderboardRow>();
}

/// <summary>客户端与 demo1 服务端共用的固定标识与显示映射。</summary>
public static class GameInfo
{
    public const string Version = "0.1.0";

    public static string CharacterId(BattleCharacter character)
    {
        return character == BattleCharacter.Tia ? "tia" : "yaoya";
    }

    public static string CharacterName(string characterId)
    {
        if (characterId == "tia") return "缇亚";
        if (characterId == "yaoya") return "钥鸦";
        return string.IsNullOrEmpty(characterId) ? string.Empty : characterId;
    }
}
