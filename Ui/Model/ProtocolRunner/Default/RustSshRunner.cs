using System;
using System.IO;
using Newtonsoft.Json;
using _1RM.Model.Protocol.Base;
using _1RM.Service;

namespace _1RM.Model.ProtocolRunner.Default
{
    /// <summary>
    /// Default runner for the Rust-backed SSH terminal (in-process, via FFI to
    /// <c>ssh_rust.dll</c>).
    ///
    /// This runner does NOT launch an external exe; the session is driven by
    /// <c>RustTerminalHost</c> through the FFI bridge.
    /// </summary>
    public class RustSshRunner : InternalDefaultRunner
    {
        public new static string Name = "Rust SSH (Built-in)";

        [JsonConstructor]
        public RustSshRunner(string ownerProtocolName) : base(ownerProtocolName)
        {
            base._name = Name;
        }
    }
}
