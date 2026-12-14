using NvpwrControlBlackwell;
namespace VictusPowerUnlockGui;
internal static class Ada4050RomTests
{
 internal static void Run()
 {
  const string pci=@"PCI\VEN_10DE&DEV_28A1&SUBSYS_8BD4103C";
  var profile=GpuProfiles.Detect("RTX 4050 Laptop",pci);
  if(profile==null||profile.AlternativeStockWatts==null||!profile.AlternativeStockWatts.Contains(120))throw new Exception("Reviewed HP 4050 candidate missing.");
  var unrelated=GpuProfiles.Detect("RTX 4050 Laptop",pci.Replace("8BD4103C","1111103C"));
  if(unrelated?.AlternativeStockWatts?.Contains(120)==true)throw new Exception("HP 120 W variant leaked to other boards.");
  // Synthetic geometry, not the tester's ROM or validation cache.
  var b=new byte[0x20000]; const int table=0x200,entry=table+0x32+2*0x53;
  foreach(int start in new[]{0,0x10000})
  {
   b[start]=0x55;b[start+1]=0xAA;b[start+0x18]=0x40;
   "PCIR"u8.CopyTo(b.AsSpan(start+0x40));BitConverter.GetBytes((ushort)0x10DE).CopyTo(b,start+0x44);BitConverter.GetBytes((ushort)0x28A1).CopyTo(b,start+0x46);
   b[start+table]=0x30;b[start+table+1]=0x32;b[start+table+2]=0x53;b[start+table+3]=3;
   b[start+entry]=1;
   foreach(var pair in new[]{(2,5000u),(6,80000u),(10,120000u),(26,75000u)})BitConverter.GetBytes(pair.Item2).CopyTo(b,start+entry+pair.Item1);
  }
  string dir=Path.Combine(Path.GetTempPath(),"AdaRomTest-"+Guid.NewGuid());Directory.CreateDirectory(dir);
  string? old=Environment.GetEnvironmentVariable("PROPHECY_STATE_DIR");Environment.SetEnvironmentVariable("PROPHECY_STATE_DIR",Path.Combine(dir,"state"));
  try
  {
   string path=Path.Combine(dir,"synthetic.rom");File.WriteAllBytes(path,b);
   var r=VbiosResolver.ResolveFromRom(path,profile,"fixture",pci);
   if(!r.Resolved||r.StockMaxW!=120||r.RomImageCount!=2||r.MatchingRomImageCount!=2||r.CandidateCount!=1||r.RecordBaseMw!=75000||r.ShadowOffset!=entry+10)throw new Exception("HP Ada mirrored 120 W structural resolution failed.");
   BitConverter.GetBytes(76000u).CopyTo(b,0x10000+entry+26);File.WriteAllBytes(path,b);
   if(VbiosResolver.ResolveFromRom(path,profile,"divergent",pci).Resolved)throw new Exception("Divergent power mirrors accepted.");
   foreach(int start in new[]{0,0x10000})
   {
    BitConverter.GetBytes(115000u).CopyTo(b,start+entry+6);
    BitConverter.GetBytes(140000u).CopyTo(b,start+entry+10);
    BitConverter.GetBytes(75000u).CopyTo(b,start+entry+26);
   }
   File.WriteAllBytes(path,b);
   r=VbiosResolver.ResolveFromRom(path,profile,"95.07.1C.00.18",pci);
   if(!r.Resolved||r.StockMaxW!=140||r.RecordDefaultMw!=115000||r.CandidateCount!=1||r.ShadowOffset!=entry+10)
    throw new Exception("Reviewed 4050 115 W default / 140 W max resolution failed.");
   if(VbiosResolver.ResolveFromRom(path,profile,"95.07.1C.00.19",pci).Resolved)
    throw new Exception("Reviewed VBIOS search leaked to an unreviewed version.");
   if(VbiosResolver.ResolveFromRom(path,profile,"95.07.1C.00.18",pci.Replace("DEV_28A1","DEV_28E1")).Resolved)
    throw new Exception("Reviewed VBIOS accepted a different PCI device.");
   BitConverter.GetBytes(139000u).CopyTo(b,0x10000+entry+10);File.WriteAllBytes(path,b);
   if(VbiosResolver.ResolveFromRom(path,profile,"95.07.1C.00.18",pci).Resolved)
    throw new Exception("Reviewed 140 W variant accepted mismatched mirrors.");
  }
  finally{Environment.SetEnvironmentVariable("PROPHECY_STATE_DIR",old);Directory.Delete(dir,true);}
 }
}
