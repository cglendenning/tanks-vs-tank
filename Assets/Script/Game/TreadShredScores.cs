using TreadShred.Progression;
using UnityEngine;

public static class TreadShredScores
{
    private const string HighScoreKey = "TreadShredBestRun";

    public static ScoreRun Run { get; } = new ScoreRun();

    public static int HighScore => PlayerPrefs.GetInt(HighScoreKey, 0);

    public static bool RecordScore(int score)
    {
        if (score <= HighScore)
            return false;
        PlayerPrefs.SetInt(HighScoreKey, score);
        PlayerPrefs.Save();
        return true;
    }
}
