namespace ReportService.Classification;

public interface ICategoryClassifier
{
    // Model dosyası bulunamadıysa false; servis yine çalışır, yalnızca öneri verilmez
    bool IsAvailable { get; }

    // Model fotoğrafın vektörünü de döndürüyorsa true (eski model dosyasında yok)
    bool SupportsEmbedding { get; }

    // Kategori kodu → olasılık (toplamı 1)
    IReadOnlyDictionary<string, float> Classify(Stream imageStream);

    // Fotoğrafın normalize edilmiş CLIP vektörü; iki fotoğrafın benzerliği iki vektörün iç çarpımı (-1…1)
    float[] Embed(Stream imageStream);
}
