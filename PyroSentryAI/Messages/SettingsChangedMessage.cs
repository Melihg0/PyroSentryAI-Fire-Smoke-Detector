using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PyroSentryAI.Messages
{
    /// <summary>
    /// Genel kamera ayarları (FPS, Güven Eşiği) değiştiğinde bildiren mesaj.
    /// </summary>
    public record SettingsChangedMessage(int NewAnalysisFps, decimal NewConfidenceThreshold);
}
