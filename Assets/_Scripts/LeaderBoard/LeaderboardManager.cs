using UnityEngine;
using Unity.Services.Leaderboards;
using Unity.Services.Authentication;
using System.Threading.Tasks;
using System.Collections.Generic;
using System;
using Unity.Services.Leaderboards.Exceptions;

namespace Unity.Services.Samples.ServerlessMultiplayerGame
{
    public static class LeaderboardManager
    {
        public static async Task SubmitScore(int pointsToAdd)
        {
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

            var metadata = new Dictionary<string, string> {
        { "displayName", CloudSaveManager.instance.playerName }
    };

            var options = new AddPlayerScoreOptions
            {
                Metadata = metadata
            };

            try
            {
                await LeaderboardsService.Instance.AddPlayerScoreAsync("lead_grid_board", pointsToAdd, options); //  just the delta
                Debug.Log($"[Leaderboard] Submitted +{pointsToAdd} points");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Leaderboard] Submit failed: {ex.Message}");
            }
        }

    }
}