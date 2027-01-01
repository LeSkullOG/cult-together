using System;
using System.IO;
using System.Linq;
using System.Text;
using Flock.SharedCrusades;
using Mono.Cecil;

int checks = 0;
void Check(bool condition, string message)
{
    ++checks;
    if (!condition) throw new Exception(message);
}
void Reject(Action action, string message)
{
    bool rejected = false;
    try { action(); }
    catch (Exception exception) when (exception is InvalidDataException || exception is EndOfStreamException || exception is DecoderFallbackException) { rejected = true; }
    Check(rejected, message);
}
BinaryReader Body(Action<BinaryWriter> write)
{
    var stream = new MemoryStream();
    using (var writer = new BinaryWriter(stream, Encoding.UTF8, true)) write(writer);
    stream.Position = 0;
    return new BinaryReader(stream);
}

Check(OfflineReturnPolicy.ShouldUseNativeExit(false, false, 1), "Portal correction must retain the verified solo path.");
Check(OfflineReturnPolicy.ShouldUseNativeExit(false, true, 2), "Portal correction must apply to two couch co-op players.");
Check(OfflineReturnPolicy.ShouldUseNativeExit(false, true, 1), "Portal correction must handle a couch join/drop transition with one player.");
Check(!OfflineReturnPolicy.ShouldUseNativeExit(true, false, 1), "Portal correction must not change an online solo-shaped session.");
Check(!OfflineReturnPolicy.ShouldUseNativeExit(true, true, 2), "Portal correction must not change an online two-player session.");
Check(!OfflineReturnPolicy.ShouldUseNativeExit(false, false, 2), "Portal correction must not treat an inconsistent two-body solo state as couch co-op.");
foreach (int players in new[] { 0, 3, 4 })
{
    Check(!OfflineReturnPolicy.ShouldUseNativeExit(false, false, players), "Portal correction must reject unsupported offline player counts.");
    Check(!OfflineReturnPolicy.ShouldUseNativeExit(false, true, players), "Portal correction must reject unsupported couch player counts.");
}

foreach (Kind expected in Enum.GetValues<Kind>())
{
    byte[] packet = Wire.Pack(expected, uint.MaxValue, writer => { writer.Write("Lamb 🐑"); writer.Write(12.5f); });
    using var reader = Wire.Open(packet, out Kind kind, out uint epoch);
    Check(kind == expected && epoch == uint.MaxValue, "Header round trip failed.");
    Check(Wire.Text(reader) == "Lamb 🐑" && Wire.Number(reader) == 12.5f, "Payload round trip failed.");
    Wire.End(reader);
}
Check(Wire.Newer(1, uint.MaxValue), "Sequence wrap must advance.");
Check(!Wire.Newer(7, 7) && !Wire.Newer(6, 7), "Old/duplicate sequence must not advance.");
Reject(() => Wire.Open(Array.Empty<byte>(), out _, out _), "Empty packet accepted.");
Reject(() => Wire.Open(new byte[Wire.MaxPacket + 1], out _, out _), "Oversized packet accepted.");
byte[] badMagic = Wire.Pack(Kind.Room, 1, _ => { }); badMagic[0] ^= 1;
Reject(() => Wire.Open(badMagic, out _, out _), "Bad magic accepted.");
byte[] badVersion = Wire.Pack(Kind.Room, 1, _ => { }); badVersion[4]++;
Reject(() => Wire.Open(badVersion, out _, out _), "Bad version accepted.");
byte[] badKind = Wire.Pack(Kind.Room, 1, _ => { }); badKind[5] = 255;
Reject(() => Wire.Open(badKind, out _, out _), "Unknown message accepted.");
foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 10000001f })
{
    using var reader = Body(writer => writer.Write(invalid));
    Reject(() => Wire.Number(reader), "Invalid numeric state accepted.");
}
using (var reader = Body(writer => writer.Write("long"))) Reject(() => Wire.Text(reader, 3), "Oversized text accepted.");
using (var reader = Body(writer => writer.Write(new byte[] { 0xff, 0xff, 0xff, 0xff, 0xff }))) Reject(() => Wire.Text(reader), "Malformed seven-bit length accepted.");
using (var reader = Body(writer => writer.Write(new byte[] { 1, 0xff }))) Reject(() => Wire.Text(reader), "Invalid UTF-8 accepted.");
using (var reader = Body(writer => writer.Write(new byte[] { 5, 65 }))) Reject(() => Wire.Text(reader), "Truncated text accepted.");
foreach (int length in new[] { -1, Wire.MaxBlob + 1, int.MaxValue, 4 })
{
    using var reader = Body(writer => writer.Write(length));
    Reject(() => Wire.Blob(reader), "Invalid/truncated blob accepted.");
}
using (var reader = Body(writer => { writer.Write(3); writer.Write(new byte[] { 7, 8, 9 }); }))
    Check(Wire.Blob(reader).SequenceEqual(new byte[] { 7, 8, 9 }), "Blob round trip failed.");
using (var reader = Body(writer => writer.Write((byte)1))) Reject(() => Wire.End(reader), "Trailing data accepted.");

// Exercise every truncated prefix of a valid packet without allocating from an unbounded length.
var complete = Wire.Pack(Kind.Scene, 17, writer => { writer.Write("Game Biome 1"); writer.Write(3); writer.Write(new byte[] { 1, 2, 3 }); });
for (int length = 0; length < complete.Length; ++length)
{
    byte[] truncated = complete.Take(length).ToArray();
    Reject(() => { using var reader = Wire.Open(truncated, out _, out _); Wire.Text(reader); Wire.Blob(reader); Wire.End(reader); }, "Truncated prefix accepted at " + length);
}

string workspace = args.Length > 0 ? Path.GetFullPath(args[0]) : Directory.GetCurrentDirectory();
string managed = args.Length > 1 ? args[1] : @"M:\Steam\steamapps\common\Cult of the Lamb\Cult Of The Lamb_Data\Managed";
var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(managed);
resolver.AddSearchDirectory(Path.Combine(workspace, "BepInEx", "BepInEx", "core"));
resolver.AddSearchDirectory(Path.Combine(workspace, "Flock", "BepInEx", "plugins", "Flock"));
var parameters = new ReaderParameters { AssemblyResolver = resolver };
using var game = AssemblyDefinition.ReadAssembly(Path.Combine(managed, "Assembly-CSharp.dll"), parameters);
using var flock = AssemblyDefinition.ReadAssembly(Path.Combine(workspace, "Flock", "BepInEx", "plugins", "Flock", "Flock.dll"), parameters);
using var companion = AssemblyDefinition.ReadAssembly(Path.Combine(workspace, "SharedCrusades", "bin", "Release", "net472", "Flock.SharedCrusades.dll"), parameters);
foreach (var type in companion.MainModule.Types)
{
    foreach (var attribute in type.CustomAttributes.Where(attribute => attribute.AttributeType.FullName == "HarmonyLib.HarmonyPatch" && attribute.ConstructorArguments.Count >= 2))
    {
        var target = ((TypeReference)attribute.ConstructorArguments[0].Value).Resolve();
        string method = (string)attribute.ConstructorArguments[1].Value;
        Check(target.Methods.Count(candidate => candidate.Name == method) == 1, "Missing/ambiguous hook: " + target.FullName + "." + method);
    }
}
var session = flock.MainModule.Types.Single(type => type.FullName == "Flock.Game.Session");
var offlinePortal = companion.MainModule.Types.Single(type => type.FullName == "Flock.SharedCrusades.OfflineReturnPatch");
var offlinePrefix = offlinePortal.Methods.Single(method => method.Name == "Prefix");
var offlineWrites = offlinePrefix.Body.Instructions.Where(instruction => instruction.OpCode.Code is Mono.Cecil.Cil.Code.Stfld or Mono.Cecil.Cil.Code.Stsfld).Select(instruction => ((FieldReference)instruction.Operand).FullName).ToArray();
Check(offlineWrites.Length == 2 && offlineWrites.All(field => field.Contains("Interaction_TeleportHome::Debug_WarpIn") || field.Contains("Interaction_TeleportHome::TeleportOutOnlyInteractingPlayer")), "Offline portal correction must only set portal flags, preserving both player bodies and co-op state.");
Check(!offlinePrefix.Body.Instructions.Any(instruction => instruction.Operand is MethodReference method && (method.Name.Contains("RemovePlayer") || method.Name.Contains("CleanAllCharacters") || method.Name == "ToShip" || method.Name == "Save")), "Offline portal correction must leave player removal, scene loading, and saving to the native completion flow.");
Check(session.Methods.Any(method => method.Name == "ApplyWorld" && method.Parameters.Count == 3), "Flock world application hook changed.");
Check(session.Methods.Any(method => method.Name == "ResetWorldManagers" && method.Parameters.Count == 0), "Flock manager reset hook changed.");
Check(session.Fields.Any(field => field.Name == "_applyFailed" && field.FieldType.FullName == "System.Boolean"), "Flock application result field changed.");
var pool = game.MainModule.Types.Single(type => type.Name == "ObjectPool");
Check(pool.Fields.Any(field => field.Name == "loadedAddressables") && pool.Fields.Any(field => field.Name == "loadedFromResources"), "Pool asset lookup fields changed.");
int guardCount = 0;
foreach (var type in game.MainModule.Types)
{
    TypeDefinition ancestor = type;
    bool guarded = false;
    while (ancestor != null && ancestor.Module == game.MainModule)
    {
        if (ancestor.FullName is "UnitObject" or "Projectile" or "PickUp") { guarded = true; break; }
        ancestor = ancestor.BaseType?.Resolve();
    }
    if (guarded) guardCount += type.Methods.Count(method => !method.IsAbstract && method.Parameters.Count == 0 && method.Name is "Update" or "FixedUpdate" or "LateUpdate");
}
Check(guardCount > 100, "Enemy/projectile simulation guard coverage unexpectedly low.");
Console.WriteLine($"PASS: {checks} checks; {guardCount} simulation methods found in the installed game.");
Console.WriteLine("Game assembly MVID: " + game.MainModule.Mvid);
Console.WriteLine("These are packet and metadata checks, not a live Unity or two-PC gameplay test.");
