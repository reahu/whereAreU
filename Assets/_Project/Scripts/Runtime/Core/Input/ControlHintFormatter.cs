using System;
using System.Collections.Generic;
using System.Text;

namespace WhereAreU.Core.Input
{
    /// <summary>
    /// Replaces <c>{action}</c> placeholders in hint strings with readable button names,
    /// and extracts placeholder names for automated validation.
    /// </summary>
    public static class ControlHintFormatter
    {
        /// <summary>
        /// Replaces every <c>{name}</c> token in <paramref name="template"/> using <paramref name="resolveAction"/>.
        /// Unknown tokens are left unchanged so mistakes stay visible.
        /// </summary>
        public static string Format(string template, Func<string, string> resolveAction)
        {
            if (string.IsNullOrEmpty(template) || resolveAction == null || template.IndexOf('{') < 0)
            {
                return template ?? string.Empty;
            }

            var builder = new StringBuilder(template.Length + 16);
            var index = 0;
            while (index < template.Length)
            {
                var open = template.IndexOf('{', index);
                if (open < 0)
                {
                    builder.Append(template, index, template.Length - index);
                    break;
                }

                var close = template.IndexOf('}', open + 1);
                if (close < 0)
                {
                    builder.Append(template, index, template.Length - index);
                    break;
                }

                builder.Append(template, index, open - index);
                var token = template.Substring(open + 1, close - open - 1);
                var replacement = resolveAction(token);
                if (!string.IsNullOrEmpty(replacement))
                {
                    builder.Append(replacement);
                }
                else
                {
                    builder.Append(template, open, close - open + 1);
                }

                index = close + 1;
            }

            return builder.ToString();
        }

        /// <summary>
        /// Returns every <c>{name}</c> token found in <paramref name="template"/>, in order.
        /// </summary>
        public static List<string> ExtractTokens(string template)
        {
            var tokens = new List<string>();
            if (string.IsNullOrEmpty(template))
            {
                return tokens;
            }

            var index = 0;
            while (index < template.Length)
            {
                var open = template.IndexOf('{', index);
                if (open < 0)
                {
                    break;
                }

                var close = template.IndexOf('}', open + 1);
                if (close < 0)
                {
                    break;
                }

                tokens.Add(template.Substring(open + 1, close - open - 1));
                index = close + 1;
            }

            return tokens;
        }
    }
}
