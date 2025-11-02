using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Leaderboards;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Newtonsoft.Json.Linq;
using System;

public class LeaderboardUI : MonoBehaviour
{
    [SerializeField] private GameObject leaderboardPanel;
    [SerializeField] private Transform entryContainer;
    [SerializeField] private GameObject entryPrefab;
    [SerializeField] private Button closeButton;

    private const string leaderboardId = "lead_grid_board";

    void Start()
    {
        closeButton.onClick.AddListener(() => leaderboardPanel.SetActive(false));
    }

    public async void ShowLeaderboard()
    {
        leaderboardPanel.SetActive(true);
        await FetchAndDisplayLeaderboard();
    }

    private async Task FetchAndDisplayLeaderboard()
    {
        foreach (Transform child in entryContainer)
            Destroy(child.gameObject);

        var scores = await LeaderboardsService.Instance.GetScoresAsync(
            leaderboardId,
            new GetScoresOptions { Limit = 20, IncludeMetadata = true }
        );

        foreach (var entry in scores.Results)
        {
            var row = Instantiate(entryPrefab, entryContainer);

            string displayName = "Unknown";
            if (!string.IsNullOrEmpty(entry.Metadata))
            {
                try
                {
                    var json = JObject.Parse(entry.Metadata);
                    displayName = json["displayName"]?.ToString() ?? "Unknown";
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"Failed to parse metadata: {entry.Metadata}, Error: {ex.Message}");
                }
            }

            string rankTitle = entry.Rank == 0 ? "General" : "Vice General";
            row.transform.Find("RankText").GetComponent<TextMeshProUGUI>().text = $"{entry.Rank + 1}.   {rankTitle}";

            string trimmedName = displayName.Length > 15 ? displayName.Substring(0, 15) : displayName;
            row.transform.Find("NameText").GetComponent<TextMeshProUGUI>().text = $"{trimmedName}";

            row.transform.Find("ScoreText").GetComponent<TextMeshProUGUI>().text = entry.Score.ToString();
        }
    }
}
