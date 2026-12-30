namespace SuperAbp.Exam;

public static class ExamDomainErrorCodes
{
    public static class Questions
    {
        public const string ContentAlreadyExists = "Exam:Question:0001";
        public const string CorrectCountError = "Exam:Question:0002";
        public const string InsufficientQuantity = "Exam:Question:0003";
        public const string KnowledgePointNotInQuestionBank = "Exam:Question:0004";
    }

    public static class KnowledgePoints
    {
        public const string NameAlreadyExists = "Exam:KnowledgePoint:0001";
        public const string ParentNotInSameQuestionBank = "Exam:KnowledgePoint:0002";
        public const string CircularReference = "Exam:KnowledgePoint:0003";
        public const string HasChildrenCannotDelete = "Exam:KnowledgePoint:0004";
    }

    public static class QuestionBanks
    {
        public const string TitleAlreadyExists = "Exam:QuestionBank:0001";
    }

    public static class QuestionOptions
    {
        public const string ContentAlreadyExists = "Exam:QuestionOption:0001";
    }

    public static class Papers
    {
        public const string NameAlreadyExists = "Exam:Paper:0001";
        public const string SectionOrderAlreadyExist = "Exam:Paper:0002";
        public const string PaperUsedByExam = "Exam:Paper:0003";
        public const string KnowledgePointNotInQuestionBank = "Exam:Paper:0004";
    }

    public static class PaperSections
    {
    }

    public static class PaperQuestions
    {
    }

    public static class UserExams
    {
        public const string UnfinishedAlreadyExists = "Exam:UserExams:0001";
        public const string Unfinished = "Exam:UserExams:0002";
        public const string InvalidStatus = "Exam:UserExams:0003";
        public const string MaxNumberOfTimesExceeded = "Exam:UserExams:0004";
    }

    public static class Announcements
    {
        public const string CannotUpdatePublished = "Exam:Announcement:0001";
    }

    public static class Exams
    {
        public const string OutOfExamTime = "Exam:Exams:0001";
        public const string InvalidStatus = "Exam:Exams:0002";
        public const string UnfinishedGrading = "Exam:Exams:0003";
    }

    public static class Notifications
    {
        public const string NotFound = "Exam:Notifications:0001";
        public const string NoRetryableDeliveries = "Exam:Notifications:0002";
    }
}
