namespace SuperAbp.Exam.QuestionManagement.QuestionBanks;

public class QuestionBankDetailDto
{
    /// <summary>
    /// 标题
    /// </summary>
    public string Title { get; set; }

    /// <summary>
    /// 备注
    /// </summary>
    public string Remark { get; set; }

    /// <summary>
    /// 内容版本号
    /// </summary>
    public long ContentVersion { get; set; }
}