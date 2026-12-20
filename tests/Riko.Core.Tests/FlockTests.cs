using Riko.Core;

namespace Riko.Core.Tests;

public class FlockTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 15, 0, 0);

    [Fact]
    public void EmptyNameGetsASuggestion()
    {
        var flock = new FlockData();
        FlockFriend friend = flock.Adopt("   ", new Random(1), Now);
        Assert.Contains(friend.Name, FriendNames.All);
        Assert.Same(friend, flock.Friend);
    }

    [Fact]
    public void NamesAreTrimmedAndShortened()
    {
        Assert.Equal("Mochi Pie", FlockFriend.CleanName("  Mochi   Pie "));
        Assert.Equal(FlockFriend.MaxNameLength, FlockFriend.CleanName(new string('a', 40)).Length);
    }

    [Fact]
    public void BothPersonalitiesHappen()
    {
        var rng = new Random(7);
        var seen = new HashSet<Personality>();
        for (int i = 0; i < 50; i++) seen.Add(new FlockData().Adopt("x", rng, Now).Personality);
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void LogCountsAndResetsNextDay()
    {
        var friend = new FlockData().Adopt("Mochi", new Random(1), Now);
        friend.Count(FlockMoment.Preen, Now);
        friend.Count(FlockMoment.Preen, Now);
        friend.Count(FlockMoment.Preen, Now);
        friend.Count(FlockMoment.Bump, Now);
        Assert.Equal(new[] { "Mochi and Riko preened each other 3 times", "They bumped heads once" },
                     friend.TodayLines(Now));
        Assert.Empty(friend.TodayLines(Now.AddDays(1)));
    }

    [Fact]
    public void ChaseStartsAndEndsAtHome()
    {
        var a = new PixelPoint(500, 800);
        var b = new PixelPoint(560, 800);
        var (leader, follower) = ChasePath.Pair(a, b, 200, 120, 1, 4);
        Assert.Equal(a, leader.PositionAt(0));
        Assert.Equal(a, leader.PositionAt(leader.DurationSeconds));
        Assert.Equal(b, follower.PositionAt(0));
        Assert.Equal(b, follower.PositionAt(follower.DurationSeconds));
        Assert.True(follower.DurationSeconds > leader.DurationSeconds);
    }

    [Fact]
    public void ChaseStaysAboveThePerch()
    {
        var home = new PixelPoint(500, 800);
        var (leader, _) = ChasePath.Pair(home, home, 200, 120, -1, 4);
        for (double t = 0; t <= 4; t += 0.1) Assert.True(leader.PositionAt(t).Y <= home.Y);
    }

    [Fact]
    public void ShyFriendsWaitLongerThanClingyOnes()
    {
        var timing = new FlockTiming(new Random(3));
        double shy = 0, clingy = 0;
        for (int i = 0; i < 400; i++)
        {
            shy += timing.FollowDelay(Personality.Shy).TotalSeconds;
            clingy += timing.FollowDelay(Personality.Clingy).TotalSeconds;
        }
        Assert.True(shy > clingy);
    }
}
