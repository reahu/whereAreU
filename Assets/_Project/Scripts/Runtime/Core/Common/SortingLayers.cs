using System.Collections.Generic;

namespace WhereAreU.Core.Common
{
    /// <summary>
    /// Project 2D sorting layer names in back-to-front draw order.
    /// </summary>
    public static class SortingLayers
    {
        public const string Background = "Background";
        public const string Default = "Default";
        public const string World = "World";
        public const string Characters = "Characters";
        public const string Foreground = "Foreground";
        public const string Effects = "Effects";

        /// <summary>
        /// Expected sorting layer order configured in TagManager.
        /// </summary>
        public static readonly IReadOnlyList<string> Ordered = new[]
        {
            Background,
            Default,
            World,
            Characters,
            Foreground,
            Effects,
        };
    }
}
