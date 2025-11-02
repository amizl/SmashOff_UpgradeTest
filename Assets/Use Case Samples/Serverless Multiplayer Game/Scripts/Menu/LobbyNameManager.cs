namespace Unity.Services.Samples.ServerlessMultiplayerGame
{
    public static class LobbyNameManager
    {
        static readonly string[] k_NamesPool =
        {
          "{0}'s Amazing Game",
          "The {0} Lobby",
          "The {0} Experience",
          "{0}'s Dojo of Strategy",
          "Battlefield: {0}'s Domain",
          "The House of {0}",
          "Enter {0}'s Arena",
          "Operation {0}",
          "The Realm of {0}",
          "{0} vs The World",
          "The {0} Effect",
          "Project {0}",
          "Welcome to {0}'s Chaos",
          "{0}'s Tactical Retreat",
          "The Rise of {0}",
        };

        public static string[] namesPool => k_NamesPool;

        //public static string GenerateRandomName(string playerName)
        //{
        //    var i = UnityEngine.Random.Range(0, k_NamesPool.Length);

        //    var template = k_NamesPool[i];

        //    return template.Replace("{0}", playerName);
        //}
        public static string GenerateRandomName(string playerName)
        {
            const int maxNameLength = 10;
            if (playerName.Length > maxNameLength)
            {
                playerName = playerName.Substring(0, maxNameLength - 3) + "...";
            }

            var i = UnityEngine.Random.Range(0, k_NamesPool.Length);
            var template = k_NamesPool[i];
            return template.Replace("{0}", playerName);
        }
    }
}
