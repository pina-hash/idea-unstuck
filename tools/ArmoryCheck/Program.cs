// Runs the Armory card cases (ArmoryCases.cs) against IdeaUnstuck.Core/Armory.cs.
// Exit 0 only when every case passes.
using System;
using IdeaUnstuck.SelfTest;

static class P
{
    static int Main()
    {
        int pass = 0, fail = 0;
        foreach (var c in ArmoryCases.All())
        {
            try { c.Item2(); pass++; Console.WriteLine("PASS " + c.Item1); }
            catch (Exception ex) { fail++; Console.WriteLine("FAIL " + c.Item1 + ": " + ex.Message); }
        }
        Console.WriteLine("ARMORYCHECK PASS=" + pass + " FAIL=" + fail);
        return fail == 0 && pass > 0 ? 0 : 1;
    }
}
