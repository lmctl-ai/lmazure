using System.Text;
using LmCode;
using LmAzure.Cloud;
using LmAzure.Tests;
using VmProgram = LmCode.Program;

namespace LmAzure;

public static class EntryPoint
{
    public const string Version = "0.1.5";
    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.InputEncoding = new UTF8Encoding(false);
        try
        {
            RuntimeBudget.Configure();
            int? relaunched = RuntimeBudget.RelaunchIfNeeded(args);
            if (relaunched.HasValue) return relaunched.Value;
            RuntimeBudget.Reset();
            if (args is ["--version"]) { Console.WriteLine("lmazure " + Version); return 0; }
            if (args is ["--help"] or []) { Console.WriteLine(Usage); return 0; }
            if (args is ["--notices"])
            {
                var assembly=typeof(EntryPoint).Assembly;
                foreach(var name in new[]{"THIRD_PARTY_NOTICES"}.Concat(assembly.GetManifestResourceNames().Where(n=>n.StartsWith("licenses/",StringComparison.Ordinal)).Order(StringComparer.Ordinal)))
                { using var s=assembly.GetManifestResourceStream(name)!; using var reader=new StreamReader(s); Console.WriteLine(name); Console.WriteLine(reader.ReadToEnd()); }
                return 0;
            }
            if (args is ["--lmcode-schema"] or ["--lmcode-schema", "--json"]) { Console.OpenStandardOutput().Write(Host.Schema); return 0; }
            if (args is ["--lmcode-signatures"]) { Console.Out.Write(string.Join('\n',Host.CreateRegistry().HostSignatures())+"\n"); return 0; }
            if (args is ["--self-test"])
            {
                int checks;
                try { checks=CoreSelfTests.Run(); } catch { Console.Error.WriteLine("fake transport smoke suite failed"); throw; }
                try { checks+=SafetySelfTests.Run(); } catch { Console.Error.WriteLine("fake transport safety suite failed"); throw; }
                try { checks+=CostSelfTests.Run(); } catch { Console.Error.WriteLine("fake transport cost suite failed"); throw; }
                try { checks+=CostRecoverySelfTests.Run(); } catch { Console.Error.WriteLine("fake transport cost recovery suite failed"); throw; }
                try { checks+=ReadonlyLedgerSelfTests.Run(); } catch { Console.Error.WriteLine("fake transport readonly ledger suite failed"); throw; }
                try { checks+=MetadataEvidenceSelfTests.Run(); } catch { Console.Error.WriteLine("fake metadata evidence suite failed"); throw; }
                Console.WriteLine($"lmazure fake-transport checks: {checks} passed"); return 0;
            }
            if (args.Length > 0 && args[0] == "--simulator") return SimulatorCommand.Run(args[1..]);
            if (args.Length >= 2 && args[0] == "--lmcode" && args[1] != "--dry-run") return Run(args[1..],false);
            if (args.Length >= 3 && args[0] == "--lmcode" && args[1] == "--dry-run") return Run(args[2..],true);
            if (args is ["--inventory", var kind]) { using var s=AzureSession.Mock(); var table=s.Inventory(kind); RuntimeBudget.Check(); Console.Write(table.CsvString()); return 0; }
            if (args is ["--live", "--inventory", var liveKind]) { using var s=AzureSession.Live(); var table=s.Inventory(liveKind); RuntimeBudget.Check(); Console.Write(table.CsvString()); return 0; }
            Console.Error.WriteLine("invalid arguments; use --help"); return 2;
        }
        catch (ArgumentException) { Console.Error.WriteLine("invalid configuration; LMAZURE_MAX_MEMORY_MB must be a positive whole number of MiB"); return 2; }
        catch (OutOfMemoryException) { Console.Error.WriteLine("LMAZURE_MAX_MEMORY_MB memory budget exceeded"); return Report("run",Error.Host("LMAZURE_MAX_MEMORY_MB memory budget exceeded")); }
        catch (Error e) { if(e.Message.Contains("LMAZURE_MAX_MEMORY_MB",StringComparison.Ordinal)) Console.Error.WriteLine("LMAZURE_MAX_MEMORY_MB memory budget exceeded"); return Report("run",e); }
        catch (Exception) { return Report("run",Error.Host("Azure operation failed; diagnostics suppressed to protect credentials")); }
    }

    // One terminal LMCODE_RETURN frame per invocation; exit 2/3/4 follow the phase.
    private static int Report(string phase,Error e) => ResultFrames.FailureFrame(Console.OpenStandardOutput(),e.Code=="APP_FAIL"?"app":phase,e);

    private static int Run(string[] paths,bool dry)
    {
        var output=Console.OpenStandardOutput();
        InvocationResults results;
        try
        {
            if(dry)
            {
                var files=paths.Select(Path.GetFullPath).ToArray();
                var parts=string.Join(",",files.Select((f,i)=>"{\"index\":"+i+",\"file\":"+"\""+System.Text.Json.JsonEncodedText.Encode(f)+"\""+"}"));
                results=InvocationResults.FromMetadata("{\"version\":1,\"mode\":\""+(files.Length>1?"builder":"single")+"\",\"dry\":true,\"parts\":["+parts+"]}",files);
            }
            else results=InvocationResults.FromCommand(paths);
        }
        catch(Error e) { return ResultFrames.FailureFrame(output,"cli",e); }
        var registry=Host.CreateRegistry();
        var contract=ResultContract.FromSchema(Encoding.UTF8.GetString(Host.Schema));
        foreach(var part in results.Registrations)
        {
            VmProgram program;
            try { var info=new FileInfo(part.File); if(info.Length>16*1024*1024) throw Error.Host("bytecode exceeds 16 MiB"); program=VmProgram.Load(File.ReadAllBytes(part.File),Host.Schema,registry); }
            catch(Error e) { return Report("load",e); }
            catch(Exception) { return Report("load",new Error("LOAD_BAD_BYTECODE","cannot read bytecode")); }
            var context=new Context();
            try
            {
                results.Select(part.Index,registry,context,contract);
                RuntimeBudget.Reset(); program.Run(context,registry);
                results.Complete(part.Index);
            }
            finally { Host.Dispose(context); }
        }
        return results.WriteFrame(output);
    }

    private const string Usage="""
        lmazure — Azure SDK host; fake transport by default
        lmazure --lmcode [--dry-run] FILE | --lmcode-schema [--json] | --lmcode-signatures
        lmazure --inventory KIND | --live --inventory KIND
        lmazure --self-test | --version | --notices | --help
        lmazure --simulator OP NAME [ARGS] (loopback storage SDK operations only)
        Simulator: LMAZURE_SIM_ENDPOINT=http://127.0.0.1:4577; optional
        LMAZURE_SIM_ACCOUNT, LMAZURE_SIM_KEY or LMAZURE_SIM_TOKEN. No cloud credentials.
        Live reads: LMAZURE_LIVE=1, LMAZURE_SUBSCRIPTION_ID, LMAZURE_REGION;
        DefaultAzureCredential uses your configured environment/profile/login.
        Writes also require LMAZURE_ALLOW_WRITES=1; only ledger-owned prefixed
        containers and queues may be changed/deleted. Sweep defaults to dry-run.
        LMAZURE_MAX_MEMORY_MB: positive managed allocation budget, default 4096 MiB.
        Cost ledger: $0.05 per example by default; $0.25 per process hard ceiling.
        Declare run.cost_cap before creation; run.cost_report exports estimates.
        Estimates use a conservative price table, not live billing measurements.
        CI uses fakes only, with no Azure credentials or OIDC.
        No live testing has been performed. See docs/LIVE_TESTING.md.
        """;
}
