// Copyright 2026 Google LLC.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.


// Not a C++ file: replaces the gloop pattern used by the `*_main.cc` tools
// (`BoundedBundle` of fibers writing `{index, result}` into a bounded channel,
// and a consumer fiber that buffers results and writes them in input order).

using System.Threading.Channels;

namespace Mecari;

internal static class OrderedParallel
{
    /// <summary>
    /// Runs <paramref name="process"/> on the <paramref name="inputs"/>
    /// concurrently (thread pool) and calls <paramref name="consume"/> on the
    /// results sequentially in input order, as soon as each is available. At
    /// most <paramref name="capacity"/> results are pending. The inputs are
    /// enumerated lazily on the calling thread (streaming). The first exception
    /// (in input order) is rethrown.
    /// </summary>
    public static void Process<TIn, TOut>(IEnumerable<TIn> inputs, Func<TIn, TOut> process,
                                          Action<TOut> consume, int capacity)
    {
        var channel = Channel.CreateBounded<Task<TOut>>(new BoundedChannelOptions(capacity)
        {
            SingleReader = true,
            SingleWriter = true,
        });
        Task consumer = Task.Run(async () =>
        {
            try
            {
                await foreach (Task<TOut> result in channel.Reader.ReadAllAsync().ConfigureAwait(false))
                {
                    consume(await result.ConfigureAwait(false));
                }
            }
            catch (Exception e)
            {
                channel.Writer.TryComplete(e);
                throw;
            }
        });

        try
        {
            foreach (TIn input in inputs)
            {
                Task<TOut> task = Task.Run(() => process(input));
                channel.Writer.WriteAsync(task).AsTask().GetAwaiter().GetResult();
            }
            channel.Writer.TryComplete();
        }
        catch (ChannelClosedException)
        {
            // The consumer failed; its exception is rethrown below.
        }
        catch (Exception e)
        {
            channel.Writer.TryComplete(e);
            try
            {
                consumer.GetAwaiter().GetResult();
            }
            catch
            {
                // Report the producer's exception.
            }
            throw;
        }
        consumer.GetAwaiter().GetResult();
    }
}
