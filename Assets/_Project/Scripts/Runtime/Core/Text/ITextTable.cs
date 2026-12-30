namespace WhereAreU.Core.Text
{
    /// <summary>
    /// Looks up story text by key in the current language.
    /// </summary>
    public interface ITextTable
    {
        /// <summary>
        /// Language returned by <see cref="Get"/>.
        /// </summary>
        GameLanguage Language { get; set; }

        /// <summary>
        /// Returns the text for <paramref name="key"/>, an empty string for an empty key,
        /// or <c>[key]</c> when the key is unknown so the gap is easy to see on screen.
        /// </summary>
        string Get(string key);
    }
}
