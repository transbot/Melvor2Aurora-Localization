using System;
using Aurora.Shared;

namespace AuroraProbe.Core;

internal static class OwnershipTests
{
    private sealed class Optional
    {
        public string Correct => "success";
        public int Changed => 2;
        public string Throws => throw new InvalidOperationException("getter");
        private static readonly string Existing = "found";
        public int Calls;
        public void Refresh() => Calls++;
        public void Refresh(int overload) => Calls+=100;
        public bool Wrong() => true;
        public void Fail() => throw new InvalidOperationException("invoke");
        public override string ToString() => Existing;
    }

    private static void Expect(bool value)
    {
        if (!value) throw new InvalidOperationException("Lifecycle or compatibility regression");
    }

    internal static void Run()
    {
        int stopped = 0;
        IDisposable? Language(ulong tree) => LocalizationOwner.Claim(tree, "AuroraLanguages.Core", "standalone-v1", () => stopped++);
        IDisposable? Suite(ulong tree) => LocalizationOwner.Claim(tree, "AuroraSuite.Core", "suite-v1", () => stopped+=100);
        Expect(LocalizationOwner.Claim(1,"AuroraOther.Core","suite-v1",() => {})==null);
        Expect(LocalizationOwner.Claim(1,"AuroraSuite.Core","standalone-v1",() => {})==null);
        var first = Language(1);
        Expect(first!=null && Language(1)==null);
        var second = Suite(1);
        Expect(second!=null && stopped==1 && Suite(1)==null && Language(1)==null);
        first!.Dispose();
        Expect(Language(1)==null);
        using (var other = Language(2)) Expect(other!=null);
        second!.Dispose();
        second.Dispose();
        using (var suite = Suite(1)) Expect(suite!=null && Language(1)==null && stopped==1);
        using (var fresh = Language(1)) Expect(fresh!=null);
        Console.WriteLine("PASS explicit ownership, both orders, duplicates, new session and teardown");

        var instance = new Optional();
        Expect(OptionalApi.Read<string>(instance,"Correct")=="success");
        foreach (string property in new[] {"Missing", "Changed", "Throws"})
            Expect(OptionalApi.Read<string>(instance,property)==null);
        Expect(OptionalApi.Field<string>(typeof(Optional),"Existing")=="found");
        Expect(OptionalApi.Field<Optional>(typeof(Optional),"Existing")==null);
        Expect(OptionalApi.Invoke(instance,"Refresh") && instance.Calls==1);
        foreach (string name in new[] {"Missing","Wrong","Fail"})
            Expect(!OptionalApi.Invoke(instance,name));
        Console.WriteLine("PASS member signature drift and failed optional callbacks");
    }
}
