using RMuseum.Models.Ganjoor.ViewModels;
using RMuseum.Utils;
using Xunit;

public class CommentThreadRankingTests
{
    private static GanjoorCommentSummaryViewModel Comment(int id, int likes, int dislikes = 0, params GanjoorCommentSummaryViewModel[] replies)
        => new() { Id = id, LikeCount = likes, DislikeCount = dislikes, CommentDate = new DateTime(2026, 1, 1).AddMinutes(id), Replies = replies };

    [Fact]
    public void NestedReplyPromotesEntireThreadAndRepliesStayChronological()
    {
        var nested = Comment(5, 45);
        var early = Comment(3, 0, 0, nested);
        var late = Comment(4, 10);
        var root = Comment(1, 2, 0, late, early);
        var result = GanjoorCommentThreadRanking.OrderByRating(new[] { Comment(2, 12), root });
        Assert.Same(root, result[0]);
        Assert.Equal(new[] { 3, 4 }, root.Replies.Select(r => r.Id).ToArray());
        Assert.Same(nested, early.Replies[0]);
        Assert.Equal(2, root.LikeCount);
    }

    [Fact]
    public void ScoresAreNotSummedAndDislikesCount()
    {
        var many = Comment(1, 5, 0, Comment(3, 5), Comment(4, 5), Comment(5, 50, 49));
        var best = Comment(2, 6);
        Assert.Same(best, GanjoorCommentThreadRanking.OrderByRating(new[] { many, best })[0]);
    }

    [Fact]
    public void EqualThreadScoresUseOldestRootFirst()
    {
        var older = Comment(1, 0, 0, Comment(3, 10));
        var newer = Comment(2, 10);
        Assert.Same(older, GanjoorCommentThreadRanking.OrderByRating(new[] { newer, older })[0]);
    }

    [Fact]
    public void NegativeScoresAndEmptyInputAreHandled()
    {
        var worse = Comment(1, 0, 5, Comment(3, 0, 4));
        var better = Comment(2, 0, 2);
        Assert.Same(better, GanjoorCommentThreadRanking.OrderByRating(new[] { worse, better })[0]);
        Assert.Empty(GanjoorCommentThreadRanking.OrderByRating(Array.Empty<GanjoorCommentSummaryViewModel>()));
    }
}
