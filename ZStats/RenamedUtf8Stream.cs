using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ZStats
{
    // Read-only stream of the UTF-8 encoding of pattern.Replace(text, replacement), for a replacement without '$'.
    // Throws InvalidDataException when the output would begin with U+FEFF, matching the string overload of JsonSerializer, which fails on a leading byte order mark.
    public sealed class RenamedUtf8Stream : Stream
    {
        const int MaxChars = 4096;

        readonly string text;
        readonly string replacement;
        readonly Encoder encoder = new UTF8Encoding(false, true).GetEncoder();
        readonly byte[] pending = new byte[16384];
        Match next;
        int pos;
        int replacementPos = -1;
        int start;
        int end;
        bool emitted;
        bool finished;
        bool flushed;

        public RenamedUtf8Stream(string text, Regex pattern, string replacement)
        {
            this.text = text;
            this.replacement = replacement;
            next = pattern.Match(text);
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count == 0) return 0;
            if (start == end) Refill();
            int n = Math.Min(count, end - start);
            Buffer.BlockCopy(pending, start, buffer, offset, n);
            start += n;
            return n;
        }

        // Fills pending with at least one byte, or runs the final flush and leaves it empty.
        void Refill()
        {
            start = 0;
            end = 0;
            while (end == 0 && !flushed)
            {
                if (finished)
                {
                    encoder.Convert(ReadOnlySpan<char>.Empty, pending, true, out _, out int flushedBytes, out _);
                    end = flushedBytes;
                    flushed = true;
                    continue;
                }

                ReadOnlySpan<char> span = NextSpan();
                if (finished) continue;

                if (!emitted)
                {
                    emitted = true;
                    if (span[0] == '\xFEFF') throw new InvalidDataException("The renamed text begins with a byte order mark character.");
                }

                encoder.Convert(span.Slice(0, Math.Min(MaxChars, span.Length)), pending, false, out int used, out int bytes, out _);
                end = bytes;
                if (replacementPos >= 0) replacementPos += used;
                else pos += used;
            }
        }

        // The next non-empty run of characters to emit, or an empty span once the source is finished.
        ReadOnlySpan<char> NextSpan()
        {
            while (true)
            {
                if (replacementPos >= 0)
                {
                    if (replacementPos < replacement.Length) return replacement.AsSpan(replacementPos);
                    pos = next.Index + next.Length;
                    next = next.NextMatch();
                    replacementPos = -1;
                    continue;
                }

                int limit = next.Success ? next.Index : text.Length;
                if (pos < limit) return text.AsSpan(pos, limit - pos);
                if (!next.Success)
                {
                    finished = true;
                    return ReadOnlySpan<char>.Empty;
                }
                replacementPos = 0;
            }
        }
    }
}
