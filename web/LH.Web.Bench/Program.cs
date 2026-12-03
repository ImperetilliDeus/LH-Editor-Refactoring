using System;
using System.IO;
using System.Text;
using LH.Web.Plan;

// dotnet run --project web/LH.Web.Bench [-- folder]
// Scores every .lhsample.json in the folder (default: RecognitionSamples at the repository root) twice against the
// person's answer: the plan recognition made when the sample was exported, and the plan today's recognition makes
// from the same picture, calibration and settings.
Console.OutputEncoding = Encoding.UTF8;
string folder = args.Length > 0 ? args[0] : DefaultFolder();
if (!Directory.Exists(folder))
{
    Console.WriteLine($"폴더가 없습니다: {folder}");
    Console.WriteLine("웹 편집기의 \"평가 자료 내보내기\"로 받은 .lhsample.json 파일을 이 폴더에 모으거나, 폴더를 인자로 주세요.");
    return 1;
}

string[] files = Directory.GetFiles(folder, "*.lhsample.json", SearchOption.AllDirectories);
Array.Sort(files, StringComparer.OrdinalIgnoreCase);
if (files.Length == 0)
{
    Console.WriteLine($"{folder}에 .lhsample.json 파일이 없습니다.");
    return 1;
}

var exportedTotal = new RecognitionScore();
var rerunTotal = new RecognitionScore();
int failed = 0;
Console.WriteLine($"{folder}: 샘플 {files.Length}개");
Console.WriteLine();
foreach (string file in files)
{
    string label = Path.GetFileName(file);
    RecognitionSample? sample = RecognitionSample.FromJson(File.ReadAllText(file));
    if (sample == null)
    {
        Console.WriteLine($"{label}: 평가 자료 파일이 아닙니다.");
        failed++;
        continue;
    }

    LhWorkStateDto? answer = RecognitionBench.Open(sample.Answer, out string error);
    LhWorkStateDto? exported = answer == null ? null : RecognitionBench.Open(sample.Recognized, out error);
    LhWorkStateDto? rerun = exported == null ? null : RecognitionBench.Rerun(sample, out error);
    if (answer == null || exported == null || rerun == null)
    {
        Console.WriteLine($"{label}: 읽지 못했습니다. {error}");
        failed++;
        continue;
    }

    RecognitionScore exportedScore = RecognitionScoring.Score(exported, answer);
    RecognitionScore rerunScore = RecognitionScoring.Score(rerun, answer);
    exportedTotal.Add(exportedScore);
    rerunTotal.Add(rerunScore);
    Console.WriteLine(string.IsNullOrWhiteSpace(sample.Note) ? $"{label} ({sample.Name})" : $"{label} ({sample.Name}, {sample.Note})");
    Print("  내보낼 때", exportedScore);
    Print("  지금 코드", rerunScore);
}

Console.WriteLine();
Console.WriteLine($"합계 ({files.Length - failed}개)");
Print("  내보낼 때", exportedTotal);
Print("  지금 코드", rerunTotal);
return failed > 0 ? 1 : 0;

static void Print(string label, RecognitionScore score)
{
    Console.WriteLine(
        $"{label}  벽 찾음 {score.WallRecall:P0} 맞음 {score.WallPrecision:P0} 두께 차 {score.MeanThicknessErrorMm:0}mm"
        + $" | 문·창 정답 {score.AnswerOpenings} 맞음 {score.MatchedOpenings} 종류 틀림 {score.WrongTypeOpenings} 놓침 {score.MissedOpenings} 잘못 만듦 {score.ExtraOpenings} 폭 차 {score.MeanOpeningWidthErrorMm:0}mm"
        + $" | 방 정답 {score.AnswerRooms} 맞음 {score.MatchedRooms} 만든 방 {score.RecognizedRooms} 평균 겹침 {score.MeanRoomOverlap:P0}");
}

// RecognitionSamples next to the web folder, found from the working directory upwards.
static string DefaultFolder()
{
    for (DirectoryInfo? directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory != null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "web", "LH.Web.sln")))
        {
            return Path.Combine(directory.FullName, "RecognitionSamples");
        }
    }

    return Path.Combine(Directory.GetCurrentDirectory(), "RecognitionSamples");
}
