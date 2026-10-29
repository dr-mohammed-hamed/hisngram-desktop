//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System;
using Telegram.PureGram.Guard;
using Telegram.Td.Api;

namespace Telegram.PureGram.Gates
{
    /// <summary>
    /// PureSearchGate backward-compatibility bridge delegating directly to PuregramSearchGate.
    /// Ensures zero disruption to existing callers across ViewModels and Services.
    /// </summary>
    public static class PureSearchGate
    {
        public static bool ShouldBlock(Function? function) => PuregramSearchGate.ShouldBlock(function);

        public static Object GetEmptyResult(Function function) => PuregramSearchGate.GetEmptyResult(function);
    }
}
