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

// C# replacement for absl::Status / absl::StatusOr.
//
// Porting convention: a C++ function returning absl::Status becomes a void
// method that throws StatusException on error; absl::StatusOr<T> becomes T.
// Where C++ callers branch on the error code, catch StatusException and
// inspect Code, or offer a Try* method.

using System.Diagnostics.CodeAnalysis;

namespace Mecari.Deps.Abseil;

/// <summary>Canonical error codes, numerically identical to absl::StatusCode.</summary>
public enum StatusCode
{
    Ok = 0,
    Cancelled = 1,
    Unknown = 2,
    InvalidArgument = 3,
    DeadlineExceeded = 4,
    NotFound = 5,
    AlreadyExists = 6,
    PermissionDenied = 7,
    ResourceExhausted = 8,
    FailedPrecondition = 9,
    Aborted = 10,
    OutOfRange = 11,
    Unimplemented = 12,
    Internal = 13,
    Unavailable = 14,
    DataLoss = 15,
    Unauthenticated = 16,
}

/// <summary>Exception carrying an absl-style status code.</summary>
public class StatusException : Exception
{
    public StatusException(StatusCode code, string message)
        : base(message)
    {
        Code = code;
    }

    public StatusException(StatusCode code, string message, Exception inner)
        : base(message, inner)
    {
        Code = code;
    }

    public StatusCode Code { get; }

    /// <summary>Formats like absl::Status::ToString(): "INVALID_ARGUMENT: msg".</summary>
    public override string ToString() => $"{Status.CodeName(Code)}: {Message}";
}

/// <summary>Factory helpers mirroring absl::InvalidArgumentError() etc.</summary>
public static class Status
{
    public static StatusException Error(StatusCode code, string message) => new(code, message);
    public static StatusException Cancelled(string message) => new(StatusCode.Cancelled, message);
    public static StatusException Unknown(string message) => new(StatusCode.Unknown, message);
    public static StatusException InvalidArgument(string message) => new(StatusCode.InvalidArgument, message);
    public static StatusException DeadlineExceeded(string message) => new(StatusCode.DeadlineExceeded, message);
    public static StatusException NotFound(string message) => new(StatusCode.NotFound, message);
    public static StatusException AlreadyExists(string message) => new(StatusCode.AlreadyExists, message);
    public static StatusException PermissionDenied(string message) => new(StatusCode.PermissionDenied, message);
    public static StatusException ResourceExhausted(string message) => new(StatusCode.ResourceExhausted, message);
    public static StatusException FailedPrecondition(string message) => new(StatusCode.FailedPrecondition, message);
    public static StatusException Aborted(string message) => new(StatusCode.Aborted, message);
    public static StatusException OutOfRange(string message) => new(StatusCode.OutOfRange, message);
    public static StatusException Unimplemented(string message) => new(StatusCode.Unimplemented, message);
    public static StatusException Internal(string message) => new(StatusCode.Internal, message);
    public static StatusException Unavailable(string message) => new(StatusCode.Unavailable, message);
    public static StatusException DataLoss(string message) => new(StatusCode.DataLoss, message);
    public static StatusException Unauthenticated(string message) => new(StatusCode.Unauthenticated, message);

    /// <summary>Equivalent of ABSL_RET_CHECK / RET_CHECK: throws Internal on failure.</summary>
    public static void RetCheck([DoesNotReturnIf(false)] bool condition, string? message = null,
        [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
        {
            throw Internal(message is null ? $"RET_CHECK failure: {expression}" : $"RET_CHECK failure: {expression} {message}");
        }
    }

    /// <summary>Equivalent of CHECK(): throws InvalidOperationException on failure.</summary>
    public static void Check([DoesNotReturnIf(false)] bool condition, string? message = null,
        [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message is null ? $"Check failed: {expression}" : $"Check failed: {expression} {message}");
        }
    }

    public static string CodeName(StatusCode code) => code switch
    {
        StatusCode.Ok => "OK",
        StatusCode.Cancelled => "CANCELLED",
        StatusCode.Unknown => "UNKNOWN",
        StatusCode.InvalidArgument => "INVALID_ARGUMENT",
        StatusCode.DeadlineExceeded => "DEADLINE_EXCEEDED",
        StatusCode.NotFound => "NOT_FOUND",
        StatusCode.AlreadyExists => "ALREADY_EXISTS",
        StatusCode.PermissionDenied => "PERMISSION_DENIED",
        StatusCode.ResourceExhausted => "RESOURCE_EXHAUSTED",
        StatusCode.FailedPrecondition => "FAILED_PRECONDITION",
        StatusCode.Aborted => "ABORTED",
        StatusCode.OutOfRange => "OUT_OF_RANGE",
        StatusCode.Unimplemented => "UNIMPLEMENTED",
        StatusCode.Internal => "INTERNAL",
        StatusCode.Unavailable => "UNAVAILABLE",
        StatusCode.DataLoss => "DATA_LOSS",
        StatusCode.Unauthenticated => "UNAUTHENTICATED",
        _ => $"UNKNOWN_CODE_{(int)code}",
    };
}
