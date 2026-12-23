/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials.Tests
* File: DummyLogger.cs 
*
* DummyLogger.cs is part of VNLib.Plugins.Essentials.Tests which is part of the larger 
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

using VNLib.Utils.Logging;

namespace VNLib.Plugins.Essentials.Tests.Mocks
{
    internal class DummyLogger(LogLevel logLevel = LogLevel.Verbose) : ILogProvider
    {
        public void Flush() { }
        public object GetLogProvider() => this;
        public bool IsEnabled(LogLevel level) => level == logLevel;
        public void Write(LogLevel level, string value) { }
        public void Write(LogLevel level, Exception exception, string value = "") { }
        public void Write(LogLevel level, string value, params object?[] args) { }
        public void Write(LogLevel level, string value, params ValueType[] args) { }
    }
}
