namespace Covenant.Performance {
 public enum PerformanceTier { Low, Balanced, High }
 public static class PerformancePolicy {
 public static PerformanceTier QualityTier(string name)=>name.IndexOf("Low",System.StringComparison.OrdinalIgnoreCase)>=0?PerformanceTier.Low:
 name=="Medium"||name=="Balanced"?PerformanceTier.Balanced:PerformanceTier.High;
 public static PerformanceTier Evaluate(PerformanceTier current,float frameMs,float battery,bool charging,bool memoryPressure,bool thermalPressure){
 if(memoryPressure||thermalPressure||(!charging&&battery>=0&&battery<.15f))return PerformanceTier.Low;
 if(current==PerformanceTier.High&&frameMs>25)return PerformanceTier.Balanced;
 if(current==PerformanceTier.Balanced&&frameMs>36)return PerformanceTier.Low;
 if(current!=PerformanceTier.High&&frameMs<17.5f&&(charging||battery<0||battery>.4f))return current==PerformanceTier.Low?PerformanceTier.Balanced:PerformanceTier.High;
 return current;
 }
 public static int FrameRate(PerformanceTier tier)=>60;
 public static int InferenceTokens(PerformanceTier tier)=>tier==PerformanceTier.Low?96:tier==PerformanceTier.Balanced?192:384;
 }
}
