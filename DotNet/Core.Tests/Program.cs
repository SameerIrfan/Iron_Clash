using NUnitLite;

namespace IronClash.Core.Tests
{
    public static class Program
    {
        public static int Main(string[] args) => new AutoRun(typeof(Program).Assembly).Execute(args);
    }
}
