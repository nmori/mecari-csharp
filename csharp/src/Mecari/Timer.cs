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


// C# port of mecari/timer.h (C++ class `mecari::evaluation::Timer`).
// Renamed to EvaluationTimer to avoid clashing with System.Threading.Timer.

using System.Diagnostics;
using Google.Protobuf.Collections;
using SubakoNlp.Evaluation;

namespace Mecari;

public sealed class EvaluationTimer : IDisposable
{
    private string? _name;
    private readonly Stopwatch _cpuTimer = new();
    private readonly Stopwatch _wallTimer = new();
    private readonly RepeatedField<Metric> _metrics;

    /// <summary>Timing info is stored in <paramref name="metrics"/>.</summary>
    public EvaluationTimer(RepeatedField<Metric> metrics)
    {
        _metrics = metrics;
    }

    public void Dispose() => Stop();

    /// <summary>Starts timer with the name <paramref name="name"/>.</summary>
    public void Start(string name)
    {
        Stop();
        _name = name;
        // NB: C++ uses a TSC CycleTimer (elapsed cycles) for "cpu"; both are
        // elapsed-time measurements here.
        _cpuTimer.Restart();
        _wallTimer.Restart();
    }

    /// <summary>Records CPU and wall times with the current name.</summary>
    public void Stop()
    {
        if (_name is null) return;

        _cpuTimer.Stop();
        _wallTimer.Stop();

        double cpu = _cpuTimer.Elapsed.TotalSeconds;
        double wall = _wallTimer.Elapsed.TotalSeconds;

        void AddMetric(string name, float value)
        {
            _metrics.Add(new Metric { Name = name, FloatValue = value, LossMetric = true });
        }

        AddMetric($"performance/{_name}/cpu", (float)cpu);
        AddMetric($"performance/{_name}/wall", (float)wall);

        _cpuTimer.Reset();
        _wallTimer.Reset();

        _name = null;
    }

    public static string[] MetricsNames(string timerName) =>
        [$"performance/{timerName}/cpu", $"performance/{timerName}/wall"];
}
