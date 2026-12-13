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

// C# port of subako_nlp/structured_perceptron/concurrent_feature_collector.h/.cc.

using System.Diagnostics;
using Mecari.Deps.Abseil;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;

namespace Subako.Nlp.StructuredPerceptron;

// Thread-safe feature collector, used during training.
//
// This feature indexer only collects the seen feature fingerprints.
// It does not hold weights and always returns 0 from `Id`.
//
// NOTE: Thread-local caching is optimized for sequential phases. A worker
// thread must not interleave calls to IdFromFingerprint() between multiple
// concurrent collector instances, as this triggers re-registration on every
// call. All worker threads calling IdFromFingerprint() must complete and join
// before ToMutableFeatureIndexer() or ToMutableFeatureWeights() is called.
public sealed class ConcurrentFeatureCollector : BaseFeatureIndexer
{
    private sealed class WorkerSet
    {
        public readonly HashSet<uint> Seen = [];
        public long ApproxSize;
    }

    [ThreadStatic] private static ulong t_collectorId;
    [ThreadStatic] private static WorkerSet? t_workerSet;

    private static long s_nextCollectorId;  // The first id is 1.
    private readonly ulong _collectorId = (ulong)Interlocked.Increment(ref s_nextCollectorId);

    private readonly Lock _mutex = new();
    private readonly List<WorkerSet> _workerSets = [];  // Guarded by _mutex.

    private Dictionary<uint, uint> _dic = [];
    private DenseFloatFeatureVector _weightVector = new();

    private volatile bool _isPopulated;
    private readonly StatusException? _status;

    public ConcurrentFeatureCollector(FeatureIndexerHashFunction hashFn) : base(hashFn)
    {
    }

    public ConcurrentFeatureCollector(FeatureIndexerData? featureIndexerData)
        : base(featureIndexerData?.HashFn ?? FeatureIndexerHashFunction.FARMHASH32)
    {
        try
        {
            Load(featureIndexerData);
        }
        catch (StatusException e)
        {
            _status = e;
        }
    }

    // Takes the contents of `fi` (C++ move construction); `fi` is left empty.
    public ConcurrentFeatureCollector(MutableFeatureIndexer fi) : base(fi.HashFn)
    {
        _dic = fi._dic;
        _weightVector = fi._weightVector;
        fi._dic = [];
        fi._weightVector = new DenseFloatFeatureVector();
        if (_dic.Count != _weightVector.Count)
        {
            _status = Status.InvalidArgument(
                $"dic.size() != weight_vector.size() ({_dic.Count} != {_weightVector.Count})");
        }
    }

    // NOTE: Always returns 0.
    //
    // This method is only used for collecting the keys.
    // The IDs are populated in ToMutableFeatureIndexer() or
    // ToMutableFeatureWeights().
    public override uint IdFromFingerprint(uint fp)
    {
        Debug.Assert(!_isPopulated, "IdFromFingerprint called after PopulateFromSeen");
        if (_isPopulated) return 0;
        if (_dic.ContainsKey(fp)) return 0;

        if (t_collectorId != _collectorId || t_workerSet is null)
        {
            t_workerSet = RegisterWorker();
            t_collectorId = _collectorId;
        }
        var workerSet = t_workerSet;
        if (workerSet.Seen.Add(fp))
        {
            Volatile.Write(ref workerSet.ApproxSize, workerSet.Seen.Count);
        }
        return 0;
    }

    public int ApproximateSize()
    {
        lock (_mutex)
        {
            long seenCount = 0;
            foreach (var ws in _workerSets) seenCount += Volatile.Read(ref ws.ApproxSize);
            return (int)(_dic.Count + seenCount);
        }
    }

    // The collector must not be used afterwards (C++ `&&`).
    public MutableFeatureIndexer ToMutableFeatureIndexer()
    {
        CheckStatus();
        PopulateFromSeen();
        var result = MutableFeatureIndexer.Make(_dic, _weightVector, _hashFn);
        _dic = [];
        _weightVector = new DenseFloatFeatureVector();
        return result;
    }

    // The collector must not be used afterwards (C++ `&&`).
    public MutableFeatureWeights ToMutableFeatureWeights()
    {
        CheckStatus();
        PopulateFromSeen();
        var result = MutableFeatureWeights.Make(_dic, _weightVector, _hashFn);
        _dic = [];
        _weightVector = new DenseFloatFeatureVector();
        return result;
    }

    public override int Size => throw new NotSupportedException("Not supported");

    public override float Dot(ReadOnlySpan<IndexedFloatFeature> fv) => throw new NotSupportedException("Not supported");

    public override float GetWeight(uint index) => throw new NotSupportedException("Not supported");

    public override StatusException? StatusError => _status;

    private WorkerSet RegisterWorker()
    {
        var workerSet = new WorkerSet();
        lock (_mutex)
        {
            _workerSets.Add(workerSet);
        }
        return workerSet;
    }

    private void Load(FeatureIndexerData? featureIndexerData) =>
        FeatureIndexerBuild.LoadFeatureIndexerData(featureIndexerData, _dic, _weightVector, ref _hashFn);

    private void PopulateFromSeen()
    {
        lock (_mutex)
        {
            if (_isPopulated) return;
            int totalSeen = 0;
            foreach (var ws in _workerSets) totalSeen += ws.Seen.Count;

            var fps = new List<uint>(totalSeen);
            foreach (var ws in _workerSets)
            {
                fps.AddRange(ws.Seen);
                ws.Seen.Clear();
            }
            _workerSets.Clear();

            fps.Sort();
            // std::unique + erase.
            int n = 0;
            for (int i = 0; i < fps.Count; ++i)
            {
                if (n == 0 || fps[n - 1] != fps[i]) fps[n++] = fps[i];
            }
            fps.RemoveRange(n, fps.Count - n);

            if (_dic.Count != 0)
            {
                Console.Error.WriteLine(
                    $"ConcurrentFeatureCollector started with {AbslFormat.ItoaWithCommas(_dic.Count)} features, " +
                    $"collected {AbslFormat.ItoaWithCommas(fps.Count)} new features");
            }

            _dic.EnsureCapacity(_dic.Count + fps.Count);
            foreach (uint fp in fps) _dic.TryAdd(fp, (uint)_dic.Count);
            _weightVector.Resize(_dic.Count);
            _isPopulated = true;
        }
    }
}
