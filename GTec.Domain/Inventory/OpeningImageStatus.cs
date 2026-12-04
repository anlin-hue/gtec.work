namespace GTec.Domain.Inventory;

public static class OpeningImageStatus
{
    public const string PendingUpload="PendingUpload", PendingRecognition="PendingRecognition", Recognizing="Recognizing",
        Recognized="Recognized", NeedsReview="NeedsReview", Imported="Imported";
    public static readonly IReadOnlyList<string> All=Array.AsReadOnly(new[]{PendingUpload,PendingRecognition,Recognizing,Recognized,NeedsReview,Imported});
    public static bool CanEditCandidates(string status)=>status is Recognized or NeedsReview;
    public static bool CanRecognize(string status)=>status is PendingRecognition or Recognized or NeedsReview or Recognizing;
    public static string Text(string status)=>status switch
    {PendingUpload=>"待上傳",PendingRecognition=>"待辨識",Recognizing=>"辨識中",Recognized=>"辨識完成",NeedsReview=>"需確認",Imported=>"已匯入",_=>status};
}
