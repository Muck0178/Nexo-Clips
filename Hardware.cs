namespace NexoClips;
static class Hardware {
 public static readonly string[] Codecs=["NVENC H.264","NVENC HEVC","CPU H.264","AMD H.264 (experimental)","AMD HEVC (experimental)","Intel H.264 (experimental)","Intel HEVC (experimental)"];
 public static string Encoder(string name)=>name.StartsWith("CPU")?"libx264":(name.Contains("HEVC")?"hevc":"h264")+(name.StartsWith("AMD")?"_amf":name.StartsWith("Intel")?"_qsv":"_nvenc");
}
