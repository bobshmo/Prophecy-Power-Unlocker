using System.Runtime.InteropServices;
namespace NvpwrControlBlackwell;
internal static class F7ContributionReadback
{
 internal sealed class Evidence
 {
  public uint? ValueMw {get;set;}
  public string Source {get;set;}="";
  public string Reason {get;set;}="";
  public int? BoardStatus {get;set;}
  public uint? BoardVersion {get;set;}
  public uint? BoardMask {get;set;}
  public uint? BoardSupportedMask {get;set;}
  public uint? BoardEntryCount {get;set;}
  public int? ClientStatus {get;set;}
  public uint? ClientVersion {get;set;}
  public uint? ClientSource {get;set;}
  public uint? ClientRawValue {get;set;}
 }
 internal static uint? DecodeClient(byte[] data)
 {
  if(data.Length!=1320||BitConverter.ToUInt32(data,0)!=0x10528||
     (BitConverter.ToUInt32(data,4)&1)==0||BitConverter.ToUInt32(data,44)!=0xF7)return null;
  uint value=BitConverter.ToUInt32(data,40);
  return value is >0 and <=1000000?value:null;
 }
 internal static uint? Decode(byte[] data)
 {
  if(data.Length<1760||BitConverter.ToUInt32(data,0)!=0x106E0||(BitConverter.ToUInt32(data,4)&4)==0||(BitConverter.ToUInt32(data,8)&4)==0)return null;
  uint count=BitConverter.ToUInt32(data,260);if(count==0||count>32)return null;uint? result=null;bool seen=false;
  for(int i=0;i<count;i++){int offset=264+i*8;if(BitConverter.ToUInt32(data,offset)!=0xF7)continue;if(seen)return null;seen=true;uint value=BitConverter.ToUInt32(data,offset+4);if(value is >0 and <=1000000)result=value;}
  return result;
 }
 internal static uint? Read()
 {
  return ReadDetailed().ValueMw;
 }
 internal static Evidence ReadDetailed()
 {
  var evidence=new Evidence();
  try
  {
   using var nv=new NvApiSession();if(!nv.Open(out var error)){evidence.Reason=error;return evidence;}
   int? Get(uint id,byte[] bytes)
   {
    var get=nv.GetGpuBuffer(id);if(get==null)return null;
    var mem=Marshal.AllocHGlobal(bytes.Length);
    try{Marshal.Copy(bytes,0,mem,bytes.Length);int rc=get(nv.Gpu,mem);Marshal.Copy(mem,bytes,0,bytes.Length);return rc;}
    finally{Marshal.FreeHGlobal(mem);}
   }
   var board=new byte[1760];BitConverter.GetBytes(0x106E0u).CopyTo(board,0);BitConverter.GetBytes(4u).CopyTo(board,4);
   evidence.BoardStatus=Get(0x31B7A4CD,board);
   if(evidence.BoardStatus==0)
   {
    evidence.BoardVersion=BitConverter.ToUInt32(board,0);evidence.BoardMask=BitConverter.ToUInt32(board,4);
    evidence.BoardSupportedMask=BitConverter.ToUInt32(board,8);evidence.BoardEntryCount=BitConverter.ToUInt32(board,260);
    evidence.ValueMw=Decode(board);
    if(evidence.ValueMw.HasValue){evidence.Source="board status 0x31B7A4CD";evidence.Reason="Exact bounded F7 row read.";return evidence;}
   }
   // Independent read-only client GET already used by the diagnostic reader.
   // Never substitute public CURRENT/MAX for an absent per-source request.
   var client=new byte[1320];BitConverter.GetBytes(0x10528u).CopyTo(client,0);BitConverter.GetBytes(1u).CopyTo(client,4);BitConverter.GetBytes(0xF7u).CopyTo(client,44);
   evidence.ClientStatus=Get(0x33AB0353,client);
   if(evidence.ClientStatus==0)
   {
    evidence.ClientVersion=BitConverter.ToUInt32(client,0);evidence.ClientSource=BitConverter.ToUInt32(client,44);evidence.ClientRawValue=BitConverter.ToUInt32(client,40);
    evidence.ValueMw=DecodeClient(client);
    if(evidence.ValueMw.HasValue){evidence.Source="client request GET 0x33AB0353";evidence.Reason="Versioned bounded F7 client request read; board row unavailable.";return evidence;}
   }
   evidence.Reason="No bounded F7 request from either read-only interface. Board rc="+(evidence.BoardStatus?.ToString()??"unsupported")+
    "; client rc="+(evidence.ClientStatus?.ToString()??"unsupported")+"; client raw="+(evidence.ClientRawValue?.ToString()??"unavailable")+
    ". The source may be absent/released or this driver layout unsupported; public CURRENT/MAX is not a replacement.";
  }
  catch(Exception ex){evidence.Reason=SafeError.Describe(ex);}
  return evidence;
 }
 internal static void Test()
 {
  byte[] Buffer(uint source=0xF7,uint value=140000){var b=new byte[1760];BitConverter.GetBytes(0x106E0u).CopyTo(b,0);BitConverter.GetBytes(4u).CopyTo(b,4);BitConverter.GetBytes(4u).CopyTo(b,8);BitConverter.GetBytes(1u).CopyTo(b,260);BitConverter.GetBytes(source).CopyTo(b,264);BitConverter.GetBytes(value).CopyTo(b,268);return b;}
  if(Decode(Buffer())!=140000||Decode(Buffer(0xFE))!=null||Decode(Buffer(value:uint.MaxValue))!=null)throw new Exception("F7 contribution source/release decoding failed.");
  var wrong=Buffer();wrong[0]=0;if(Decode(wrong)!=null)throw new Exception("Unknown board status version accepted.");
  var duplicate=Buffer();BitConverter.GetBytes(2u).CopyTo(duplicate,260);BitConverter.GetBytes(0xF7u).CopyTo(duplicate,272);BitConverter.GetBytes(115000u).CopyTo(duplicate,276);if(Decode(duplicate)!=null)throw new Exception("Ambiguous F7 source accepted.");
  var client=new byte[1320];BitConverter.GetBytes(0x10528u).CopyTo(client,0);BitConverter.GetBytes(1u).CopyTo(client,4);BitConverter.GetBytes(110000u).CopyTo(client,40);BitConverter.GetBytes(0xF7u).CopyTo(client,44);
  if(DecodeClient(client)!=110000)throw new Exception("F7 client request layout failed.");
  foreach(uint invalid in new[]{0u,uint.MaxValue,1000001u}){BitConverter.GetBytes(invalid).CopyTo(client,40);if(DecodeClient(client)!=null)throw new Exception("Released/invalid client request accepted.");}
  BitConverter.GetBytes(110000u).CopyTo(client,40);client[44]=0xFE;if(DecodeClient(client)!=null)throw new Exception("Wrong client source accepted.");
  client[44]=0xF7;client[0]=0;if(DecodeClient(client)!=null)throw new Exception("Unknown client layout accepted.");
 }
}
