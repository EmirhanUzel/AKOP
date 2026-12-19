namespace ReportService.Constants;

public static class InfoRequestLimits
{
    public const int QuestionMinLength = 10;
    public const int QuestionMaxLength = 500;
    public const int AnswerMinLength = 2;
    public const int AnswerMaxLength = 1000;

    // Yanıta eklenebilecek fotoğraf; yanıtta fotoğraf zorunlu değil
    public const int MaxImageCount = 3;

    // 3 fotoğraf + metin için pay
    public const long MaxRequestSizeBytes = 35 * 1024 * 1024;
}
