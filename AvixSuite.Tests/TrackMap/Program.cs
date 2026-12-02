using System;
using System.IO;

namespace Avix.TrackMap.Tests
{
    class Program
    {
        static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--golden") { Golden.Write(args[1]); return 0; }
            ProtocolTests.Run();
            GeometryTests.Run();
            LearnerTests.Run();
            FrameTests.Run();
            LinkTests.Run();
            EngineTests.Run();
            return T.Done();
        }
    }
}
