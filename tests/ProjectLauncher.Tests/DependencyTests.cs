using LibVLCSharp.Shared;
using Microsoft.Data.Sqlite;
using System.Runtime.InteropServices;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class DependencyTests
{
    [Fact]
    public void SqliteCommitsAndRollsBackAcrossConnections()
    {
        using var temp = new TemporaryDirectory();
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(temp.Path, "probe.sqlite"),
            Pooling = false
        };

        using (var connection = new SqliteConnection(builder.ConnectionString))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version = 1; CREATE TABLE probe (value TEXT NOT NULL);";
            command.ExecuteNonQuery();

            using (var transaction = connection.BeginTransaction())
            {
                command.Transaction = transaction;
                command.CommandText = "INSERT INTO probe VALUES ('committed');";
                command.ExecuteNonQuery();
                transaction.Commit();
            }
            using (var transaction = connection.BeginTransaction())
            {
                command.Transaction = transaction;
                command.CommandText = "INSERT INTO probe VALUES ('rolled back');";
                command.ExecuteNonQuery();
                transaction.Rollback();
            }
        }

        using var reopened = new SqliteConnection(builder.ConnectionString);
        reopened.Open();
        using var verification = reopened.CreateCommand();
        verification.CommandText = "PRAGMA user_version;";
        Assert.Equal(1L, verification.ExecuteScalar());
        verification.CommandText = "SELECT value FROM probe;";
        using var rows = verification.ExecuteReader();
        Assert.True(rows.Read());
        Assert.Equal("committed", rows.GetString(0));
        Assert.False(rows.Read());
    }

    [Fact]
    public async Task LibVlcDecodesLocalWave()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "tone.wav");
        using (var writer = new BinaryWriter(File.Create(path)))
        {
            const int sampleRate = 16000;
            const int dataSize = sampleRate * sizeof(short);
            writer.Write("RIFF"u8);
            writer.Write(36 + dataSize);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * sizeof(short));
            writer.Write((short)sizeof(short));
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(dataSize);
            for (int i = 0; i < sampleRate; i++)
                writer.Write((short)(Math.Sin(2 * Math.PI * 440 * i / sampleRate) * 5000));
        }

        LibVLCSharp.Shared.Core.Initialize();
        using var engine = new LibVLC("--no-video", "--no-metadata-network-access");
        using var media = new Media(engine, path, FromType.FromPath);
        using var player = new MediaPlayer(engine);
        var decoded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        player.SetAudioFormat("S16N", 16000, 1);
        player.SetAudioCallbacks((_, _, sampleCount, _) =>
        {
            if (sampleCount > 0)
                decoded.TrySetResult();
        }, null, null, null, null);
        player.EncounteredError += (_, _) => decoded.TrySetException(new InvalidOperationException("LibVLC playback failed."));
        Assert.True(player.Play(media));
        await decoded.Task.WaitAsync(TimeSpan.FromSeconds(12));
    }

    [Fact]
    public async Task LibVlcDecodesLocalVideo()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "colors.avi");
        LibVLCSharp.Shared.Core.Initialize();
        using var engine = new LibVLC("--no-audio", "--avcodec-hw=none");
        using var media = new Media(engine, path, FromType.FromPath);
        var decoded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // Reserve aligned storage for VLC's packed 16 x 16 RGB32 video buffer.
        nint allocation = Marshal.AllocHGlobal(16 * 16 * 4 + 31);
        nint pixels = (allocation + 31) & ~31;
        try
        {
            using var player = new MediaPlayer(engine);
            player.SetVideoFormat("RV32", 16, 16, 64);
            player.SetVideoCallbacks((_, planes) =>
            {
                Marshal.WriteIntPtr(planes, pixels);
                return 0;
            }, null, (_, _) =>
            {
                if (Marshal.ReadByte(pixels) != 0)
                    decoded.TrySetResult();
            });
            player.EncounteredError += (_, _) => decoded.TrySetException(new InvalidOperationException("LibVLC video playback failed."));
            Assert.True(player.Play(media));
            await decoded.Task.WaitAsync(TimeSpan.FromSeconds(12));
        }
        finally
        {
            Marshal.FreeHGlobal(allocation);
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("launcher-test-").FullName;
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
