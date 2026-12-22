using System.IO;
using System.Linq;
using Riko.Core;

namespace Riko.Core.Tests;

public class FlockTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 15, 0, 0);

    private static FlockFriend New() => new FlockData().Ensure(new Random(1), Now);

    [Fact]
    public void EverybodyHasACalmFriendCalledRika()
    {
        var flock = new FlockData();
        FlockFriend friend = flock.Ensure(new Random(1), Now);
        Assert.Equal("Rika", friend.Name);
        Assert.Equal(Personality.Calm, friend.Personality);
        Assert.True(friend.Away);                                   // not on the desktop by itself
        Assert.Same(friend, flock.Ensure(new Random(2), Now));      // yours stays yours
    }

    [Fact]
    public void OneDayItsRealNatureComesOut()
    {
        var seen = new HashSet<Personality>();
        var rng = new Random(7);
        for (int i = 0; i < 50; i++)
        {
            FlockFriend friend = new FlockData().Ensure(rng, Now);
            Assert.False(friend.OpenUp(Now.AddDays(5), rng));
            Assert.True(friend.OpenUp(Now.AddDays(13), rng));
            Assert.False(friend.OpenUp(Now.AddDays(30), rng));      // only once
            seen.Add(friend.Personality);
        }
        Assert.Equal(3, seen.Count);
        Assert.DoesNotContain(Personality.Calm, seen);
    }

    [Fact]
    public void FriendshipGrowsALittleEveryDay()
    {
        FlockFriend friend = New();
        for (int i = 0; i < 50; i++) friend.Together(FlockMoment.Preen, Now);
        Assert.Equal(5 + FlockFriend.DailyFriendship, friend.Friendship, 3);
        friend.Together(FlockMoment.Chase, Now.AddDays(1));
        Assert.Equal(14.5, friend.Friendship, 3);
        for (int d = 2; d < 40; d++) for (int i = 0; i < 20; i++) friend.Together(FlockMoment.Berry, Now.AddDays(d));
        Assert.Equal(100, friend.Friendship);
        Assert.Equal(5, friend.Hearts);
    }

    [Fact]
    public void CloserFriendsDoMoreTogether()
    {
        var rng = new Random(3);
        HashSet<FlockMoment> At(double friendship) => Enumerable.Range(0, 200).Select(_ => FriendshipSteps.Pick(friendship, null, rng)).ToHashSet();
        Assert.Equal(new HashSet<FlockMoment> { FlockMoment.Preen, FlockMoment.Bump }, At(5));
        Assert.Contains(FlockMoment.Berry, At(20));
        Assert.DoesNotContain(FlockMoment.Swing, At(79));
        Assert.Equal(6, At(80).Count);
        Assert.Equal("playing chase", FriendshipSteps.Next(20));
        Assert.Null(FriendshipSteps.Next(80));
        for (int i = 0; i < 50; i++) Assert.NotEqual(FlockMoment.Bump, FriendshipSteps.Pick(5, FlockMoment.Bump, rng));
    }

    [Fact]
    public void OnTheBranchItNeverGetsReallySad()
    {
        FlockFriend friend = New();
        friend.LiveOnBranch(TimeSpan.FromHours(20), asleep: false);
        Assert.InRange(friend.Mood.Boredom, 0, 75);
        Assert.True(friend.Mood.Happiness >= 35);
        double bored = friend.Mood.Boredom;
        friend.CheeredUp();
        Assert.True(friend.Mood.Boredom < bored);
    }

    [Fact]
    public void AnOldFriendKeepsItsNameAndNature()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        File.WriteAllText(path, "{ \"Friend\": { \"Name\": \"Blue\", \"Personality\": \"Clingy\", \"AdoptedAt\": \"2026-12-20T10:00:00\", \"Away\": false, \"Log\": { \"Preen\": 2 } } }");
        FlockFriend friend = new FlockStore(path).Load().Friend!;
        File.Delete(path);
        Assert.Equal(("Blue", Personality.Clingy, false), (friend.Name, friend.Personality, friend.Away));
        Assert.InRange(friend.Friendship, 20, 60);
        Assert.False(friend.OpenUp(DateTime.MaxValue, new Random(1)));
    }

    [Fact]
    public void NamesAreTrimmedAndShortened()
    {
        Assert.Equal("Mochi Pie", FlockFriend.CleanName("  Mochi   Pie "));
        Assert.Equal(FlockFriend.MaxNameLength, FlockFriend.CleanName(new string('a', 40)).Length);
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
