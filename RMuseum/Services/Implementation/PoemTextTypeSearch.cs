using Microsoft.EntityFrameworkCore;
using RMuseum.Models.Ganjoor;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace RMuseum.Services.Implementation
{
    /// <summary>Text-type filtering for full-text search (1=traditional, 2=prose, 4=free verse).</summary>
    public static class PoemTextTypeSearch
    {
        public static bool IsValid(int mask) => mask >= 1 && mask <= 7;

        public static int Classify(VersePosition position) => position switch
        {
            VersePosition.Comment => 0,
            VersePosition.Paragraph => 2,
            VersePosition.Single => 4,
            _ => 1
        };

        // Each selected column must satisfy the complete search condition independently.
        // Mask 7 deliberately retains legacy title/comment and cross-type matching.
        public static Expression<Func<GanjoorPoem, bool>> Predicate(int mask, string condition) => mask switch
        {
            1 => p => EF.Functions.Contains(p.PlainTextTraditionalVerse, condition),
            2 => p => EF.Functions.Contains(p.PlainTextProse, condition),
            3 => p => EF.Functions.Contains(p.PlainTextTraditionalVerse, condition) || EF.Functions.Contains(p.PlainTextProse, condition),
            4 => p => EF.Functions.Contains(p.PlainTextFreeVerse, condition),
            5 => p => EF.Functions.Contains(p.PlainTextTraditionalVerse, condition) || EF.Functions.Contains(p.PlainTextFreeVerse, condition),
            6 => p => EF.Functions.Contains(p.PlainTextProse, condition) || EF.Functions.Contains(p.PlainTextFreeVerse, condition),
            7 => p => EF.Functions.Contains(p.PlainText, condition),
            _ => throw new ArgumentOutOfRangeException(nameof(mask))
        };

        // Used only for restricted searches. The caller retains legacy PlainText for mask 7.
        public static string ExcerptText(int mask, IEnumerable<GanjoorVerse> verses)
        {
            if (!IsValid(mask) || mask == 7)
                throw new ArgumentOutOfRangeException(nameof(mask));
            return string.Join(Environment.NewLine, verses.OrderBy(v => v.VOrder)
                .Where(v => (Classify(v.VersePosition) & mask) != 0)
                .Select(v => LanguageUtils.MakeTextSearchable(v.Text ?? string.Empty))).Trim();
        }
    }
}
