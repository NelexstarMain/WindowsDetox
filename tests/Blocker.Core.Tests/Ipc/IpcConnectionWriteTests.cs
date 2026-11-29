using Blocker.Contracts;
using Blocker.Core.Ipc;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blocker.Core.Tests.Ipc;

public sealed class IpcConnectionWriteTests
{
    [Fact]
    public async Task A_call_cancelled_while_its_frame_is_being_written_does_not_cut_the_frame()
    {
        var stream = new GatedWriteStream();
        await using var connection = new IpcConnection(stream, IpcLimits.MaxMessageBytes, TimeProvider.System, NullLogger.Instance);
        using var caller = new CancellationTokenSource();

        Task call = connection.InvokeAsync("test.method", null, TimeSpan.FromMinutes(1), caller.Token).AsTask();
        await stream.WriteStarted.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await caller.CancelAsync();
        stream.ReleaseWrite();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
        Assert.True(stream.WriteCompleted);
    }

    private sealed class GatedWriteStream : Stream
    {
        private readonly TaskCompletionSource _writeStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task WriteStarted => _writeStarted.Task;

        public bool WriteCompleted { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public void ReleaseWrite() => _release.TrySetResult();

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _writeStarted.TrySetResult();
            await _release.Task.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            WriteCompleted = true;
        }

        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await new TaskCompletionSource().Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return 0;
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
