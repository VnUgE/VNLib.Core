/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials.Tests
* File: DummyProcessingOptions.cs 
*
* DummyProcessingOptions.cs is part of VNLib.Plugins.Essentials.Tests which is part of the larger 
* VNLib collection of libraries and utilities.
*
* VNLib.Plugins.Essentials.Tests is free software: you can redistribute it and/or modify 
* it under the terms of the GNU General Public License as published
* by the Free Software Foundation, either version 2 of the License,
* or (at your option) any later version.
*
* VNLib.Plugins.Essentials.Tests is distributed in the hope that it will be useful,
* but WITHOUT ANY WARRANTY; without even the implied warranty of
* MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU 
* General Public License for more details.
*
* You should have received a copy of the GNU General Public License 
* along with VNLib.Plugins.Essentials.Tests. If not, see http://www.gnu.org/licenses/.
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;

namespace VNLib.Plugins.Essentials.Tests.Mocks
{
    internal sealed class DummyProcessingOptions : IEpProcessingOptions
    {
        public IReadOnlyCollection<string> DefaultFiles { get; set; } = [];

        public IReadOnlySet<string> ExcludedExtensions { get; set; } = new HashSet<string>();

        public FileAttributes AllowedAttributes { get; set; }

        public FileAttributes DisallowedAttributes { get; set; }

        public IReadOnlySet<IPAddress> DownStreamServers { get; set; } = new HashSet<IPAddress>();

        public TimeSpan ExecutionTimeout { get; set; } = Timeout.InfiniteTimeSpan;
    }
}
