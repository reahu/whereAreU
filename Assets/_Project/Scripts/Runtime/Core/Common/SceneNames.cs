using System.Collections.Generic;

namespace WhereAreU.Core.Common
{
    /// <summary>
    /// Scene names and canonical Build Settings order.
    /// </summary>
    public static class SceneNames
    {
        public const string MainMenu = "MainMenu";
        public const string Level_01 = "Level_01";

        /// <summary>
        /// Canonical Build Settings scene order.
        /// </summary>
        public static readonly IReadOnlyList<string> BuildOrder = new[]
        {
            MainMenu,
            Level_01,
        };
    }
}
