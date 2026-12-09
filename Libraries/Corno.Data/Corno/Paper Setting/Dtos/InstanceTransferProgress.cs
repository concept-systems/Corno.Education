namespace Corno.Data.Corno.Paper_Setting.Dtos;

public class InstanceTransferProgress
{
    public int Total { get; set; }
    public int Processed { get; set; }
    public int Transferred { get; set; }
    public int Skipped { get; set; }
    public string CurrentItem { get; set; } = "";
    public bool IsCompleted { get; set; }
    public bool HasError { get; set; }
    public bool IsCancelled { get; set; }
    public string ErrorMessage { get; set; } = "";
}
