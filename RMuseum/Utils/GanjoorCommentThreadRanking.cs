using System;
using System.Linq;
using RMuseum.Models.Ganjoor.ViewModels;

namespace RMuseum.Utils
{
    /// <summary>Ranks complete discussion threads without detaching replies.</summary>
    public static class GanjoorCommentThreadRanking
    {
        public static GanjoorCommentSummaryViewModel[] OrderByRating(GanjoorCommentSummaryViewModel[] roots)
        {
            return roots.Select(root => new { Root = root, Score = PrepareThread(root) })
                .OrderByDescending(thread => thread.Score)
                .ThenBy(thread => thread.Root.CommentDate)
                .ThenBy(thread => thread.Root.Id)
                .Select(thread => thread.Root)
                .ToArray();
        }

        private static int PrepareThread(GanjoorCommentSummaryViewModel comment)
        {
            int score = GanjoorCommentRankingScoreCalculator.ComputeRankingScore(comment.LikeCount, comment.DislikeCount);
            if (comment.Replies == null)
                return score;

            comment.Replies = comment.Replies.OrderBy(reply => reply.CommentDate)
                .ThenBy(reply => reply.Id).ToArray();
            foreach (var reply in comment.Replies)
                score = Math.Max(score, PrepareThread(reply));
            return score;
        }
    }
}
