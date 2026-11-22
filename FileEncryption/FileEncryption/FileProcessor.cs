using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace FileEncryption
{
    internal enum CryptoMode
    {
        Encrypt,
        Decrypt,
    }

    internal enum ResultKind
    {
        Success,
        Skipped,
        Failed,
        Canceled,
    }

    /// <summary>1ファイル分の結果。画面の結果一覧に1行で出す。</summary>
    internal sealed class FileResult
    {
        public string SourcePath { get; set; }
        public string OutputPath { get; set; }
        public ResultKind Kind { get; set; }
        public string Message { get; set; }

        public string KindText
        {
            get
            {
                switch (Kind)
                {
                    case ResultKind.Success:
                        return "成功";
                    case ResultKind.Skipped:
                        return "スキップ";
                    case ResultKind.Failed:
                        return "失敗";
                    default:
                        return "キャンセル";
                }
            }
        }

        /// <summary>一覧の「出力先/理由」欄に出す文字列。</summary>
        public string Detail
        {
            get
            {
                if (Kind == ResultKind.Success)
                {
                    string name = Path.GetFileName(OutputPath);
                    return string.IsNullOrEmpty(Message) ? name : name + "(" + Message + ")";
                }
                return Message;
            }
        }
    }

    /// <summary>進み具合。Fraction は全体の 0.0〜1.0。</summary>
    internal sealed class ProgressInfo
    {
        public int FileIndex { get; set; }
        public int FileCount { get; set; }
        public string CurrentFile { get; set; }
        public string Phase { get; set; }
        public double Fraction { get; set; }
    }

    internal sealed class BatchOptions
    {
        public CryptoMode Mode { get; set; }
        public string Password { get; set; }
        public bool DeleteSourceOnSuccess { get; set; }
        public int Iterations { get; set; } = FileCrypto.DefaultIterations;
    }

    /// <summary>
    /// ファイル単位の暗号化/復号とまとめて処理する部分。
    ///
    /// ・出力は元ファイルと同じフォルダ。暗号化は「元の名前.拡張子.enc」、復号は末尾の .enc を外した名前
    /// ・出力先に同名のファイルがあれば上書きせず「名前 (2).拡張子」のように番号を付ける
    /// ・いったん一時ファイルに書き、全部うまくいったときだけ本来の名前に変える。失敗・キャンセル時は一時ファイルを消す
    /// ・元ファイルは既定で残す。「成功したら元ファイルを削除」のときは、暗号化後のファイルを読み直して照合してから消す
    /// ・1回の暗号化でソルトは1つ(鍵の計算が1ファイル0.6秒ほどかかるため、まとめて使い回す。IV はファイルごとに別)
    /// </summary>
    internal static class FileProcessor
    {
        internal const string EncryptedExtension = ".enc";
        internal const string DecryptedFallbackExtension = ".dec";
        private const string _tempExtension = ".fenc-tmp";

        /// <summary>
        /// ドロップされたパス(ファイル/フォルダ混在)を、処理するファイルの一覧に展開する。
        /// フォルダはサブフォルダも含めて中のファイル全部。重複は除く。見つからない・読めないものは errors に入れる。
        /// </summary>
        public static List<string> CollectFiles(IEnumerable<string> paths, List<FileResult> errors)
        {
            List<string> files = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                if (File.Exists(path))
                {
                    AddFile(files, seen, path);
                }
                else if (Directory.Exists(path))
                {
                    CollectFromDirectory(path, files, seen, errors);
                }
                else
                {
                    errors.Add(new FileResult { SourcePath = path, Kind = ResultKind.Failed, Message = "見つかりません" });
                }
            }
            return files;
        }

        private static void CollectFromDirectory(string directory, List<string> files, HashSet<string> seen, List<FileResult> errors)
        {
            string[] childFiles;
            string[] childDirectories;
            try
            {
                childFiles = Directory.GetFiles(directory);
                childDirectories = Directory.GetDirectories(directory);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                errors.Add(new FileResult { SourcePath = directory, Kind = ResultKind.Failed, Message = "フォルダを読めません: " + ex.Message });
                return;
            }

            Array.Sort(childFiles, StringComparer.OrdinalIgnoreCase);
            Array.Sort(childDirectories, StringComparer.OrdinalIgnoreCase);
            foreach (string file in childFiles)
            {
                // 別の処理が中断して残った一時ファイルは対象にしない
                if (!file.EndsWith(_tempExtension, StringComparison.OrdinalIgnoreCase))
                {
                    AddFile(files, seen, file);
                }
            }
            foreach (string child in childDirectories)
            {
                CollectFromDirectory(child, files, seen, errors);
            }
        }

        private static void AddFile(List<string> files, HashSet<string> seen, string path)
        {
            string fullPath = Path.GetFullPath(path);
            if (seen.Add(fullPath))
            {
                files.Add(fullPath);
            }
        }

        /// <summary>暗号化後のファイル名(番号付け前)。例: "a.txt" → "a.txt.enc"</summary>
        public static string GetEncryptedName(string fileName)
        {
            return fileName + EncryptedExtension;
        }

        /// <summary>
        /// 復号後のファイル名(番号付け前)。例: "a.txt.enc" → "a.txt"。
        /// .enc で終わらない名前のときは ".dec" を付ける(元の名前を当てられないため)。
        /// </summary>
        public static string GetDecryptedName(string fileName)
        {
            if (fileName.Length > EncryptedExtension.Length && fileName.EndsWith(EncryptedExtension, StringComparison.OrdinalIgnoreCase))
            {
                return fileName.Substring(0, fileName.Length - EncryptedExtension.Length);
            }
            return fileName + DecryptedFallbackExtension;
        }

        /// <summary>
        /// directory に fileName が無ければそのまま、あれば「名前 (2).拡張子」「名前 (3).拡張子」…の空いている名前のフルパスを返す。
        /// keepSuffix には番号の後ろに残す部分を渡す(暗号化なら ".txt.enc" のように元の拡張子ごと残し、復号で元の拡張子に戻るようにする)。
        /// </summary>
        public static string MakeUniquePath(string directory, string fileName, string keepSuffix, Func<string, bool> exists)
        {
            string first = Path.Combine(directory, fileName);
            if (!exists(first))
            {
                return first;
            }

            string stem = fileName.Substring(0, fileName.Length - keepSuffix.Length);
            if (stem.Length == 0)
            {
                // ".gitignore" のように拡張子しか無い名前は、名前全体の後ろに番号を付ける
                stem = keepSuffix;
                keepSuffix = "";
            }
            for (int n = 2; ; n++)
            {
                string candidate = Path.Combine(directory, stem + " (" + n + ")" + keepSuffix);
                if (!exists(candidate))
                {
                    return candidate;
                }
            }
        }

        // 出力名のうち、番号付けのときに後ろに残す部分
        internal static string GetKeepSuffix(CryptoMode mode, string outputName)
        {
            if (mode == CryptoMode.Encrypt)
            {
                string original = outputName.Substring(0, outputName.Length - EncryptedExtension.Length);
                return Path.GetExtension(original) + EncryptedExtension;
            }
            return Path.GetExtension(outputName);
        }

        private static bool PathExists(string path)
        {
            return File.Exists(path) || Directory.Exists(path);
        }

        /// <summary>
        /// まとめて処理する。結果は入力の順に1件ずつ返す(フォルダ展開時のエラーも含む)。
        /// キャンセルされたら、処理中のファイルと残りのファイルは「キャンセル」になる(書きかけの出力は残さない)。
        /// </summary>
        public static List<FileResult> Run(IEnumerable<string> inputPaths, BatchOptions options, IProgress<ProgressInfo> progress, CancellationToken cancel)
        {
            List<FileResult> results = new List<FileResult>();
            List<string> files = CollectFiles(inputPaths, results);

            long[] work = files.Select(f => GetWork(f, options.Mode)).ToArray();
            long totalWork = Math.Max(1, work.Sum());
            long doneWork = 0;

            Dictionary<string, DerivedKey> keyCache = new Dictionary<string, DerivedKey>();
            DerivedKey encryptionKey = null;
            try
            {
                for (int i = 0; i < files.Count; i++)
                {
                    string file = files[i];
                    if (cancel.IsCancellationRequested)
                    {
                        results.Add(new FileResult { SourcePath = file, Kind = ResultKind.Canceled, Message = "キャンセルしました" });
                        continue;
                    }

                    int index = i;
                    long fileDone = 0;
                    Action<string> report = phase => progress?.Report(new ProgressInfo
                    {
                        FileIndex = index,
                        FileCount = files.Count,
                        CurrentFile = file,
                        Phase = phase,
                        Fraction = Math.Min(1.0, (double)(doneWork + fileDone) / totalWork),
                    });
                    Action<long> onProgress = bytes =>
                    {
                        fileDone = Math.Min(work[index], fileDone + bytes);
                        report(options.Mode == CryptoMode.Encrypt ? "暗号化中" : "復号中");
                    };
                    report("準備中");

                    Func<FileHeader, DerivedKey> keyProvider = header => GetCachedKey(keyCache, options.Password, header, () => report("鍵を計算中"));
                    Func<DerivedKey> encryptionKeyProvider = () =>
                    {
                        if (encryptionKey == null)
                        {
                            report("鍵を計算中");
                            encryptionKey = DerivedKey.Create(options.Password, options.Iterations);
                            // 暗号化直後の照合(元ファイル削除時)で同じ鍵をもう一度計算しなくて済むよう、キャッシュにも入れておく
                            keyCache[GetCacheKey(encryptionKey.Salt, encryptionKey.Iterations)] = encryptionKey;
                        }
                        return encryptionKey;
                    };

                    results.Add(ProcessFile(file, options, encryptionKeyProvider, keyProvider, onProgress, cancel));
                    doneWork += work[index];
                }
            }
            finally
            {
                foreach (DerivedKey key in keyCache.Values)
                {
                    key.Dispose();
                }
            }
            progress?.Report(new ProgressInfo { FileIndex = files.Count, FileCount = files.Count, Phase = "完了", Fraction = 1.0 });
            return results;
        }

        private static long GetWork(string file, CryptoMode mode)
        {
            try
            {
                long length = new FileInfo(file).Length;
                // 復号は照合と書き出しで2回読む
                return mode == CryptoMode.Encrypt ? length : length * 2;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return 0;
            }
        }

        private static string GetCacheKey(byte[] salt, int iterations)
        {
            return Convert.ToBase64String(salt) + "/" + iterations;
        }

        private static DerivedKey GetCachedKey(Dictionary<string, DerivedKey> cache, string password, FileHeader header, Action onDerive)
        {
            string cacheKey = GetCacheKey(header.Salt, header.Iterations);
            DerivedKey key;
            if (!cache.TryGetValue(cacheKey, out key))
            {
                onDerive();
                key = DerivedKey.Derive(password, header.Salt, header.Iterations);
                cache[cacheKey] = key;
            }
            return key;
        }

        /// <summary>1ファイルを処理する。例外は投げず、結果にして返す。</summary>
        internal static FileResult ProcessFile(string sourcePath, BatchOptions options, Func<DerivedKey> encryptionKeyProvider,
            Func<FileHeader, DerivedKey> keyProvider, Action<long> onProgress, CancellationToken cancel)
        {
            FileResult result = new FileResult { SourcePath = sourcePath };
            string directory = Path.GetDirectoryName(sourcePath);
            string sourceName = Path.GetFileName(sourcePath);
            string outputName = options.Mode == CryptoMode.Encrypt ? GetEncryptedName(sourceName) : GetDecryptedName(sourceName);
            string tempPath = Path.Combine(directory, "~" + sourceName + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + _tempExtension);

            try
            {
                // FileShare.Read: 処理中(特に復号の1周目と2周目の間)に他から書き換えられないようにする
                using (FileStream input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan))
                {
                    if (options.Mode == CryptoMode.Encrypt && FileHeader.HasMagic(input))
                    {
                        result.Kind = ResultKind.Skipped;
                        result.Message = "すでに暗号化されたファイルです";
                        return result;
                    }

                    using (FileStream output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                    {
                        if (options.Mode == CryptoMode.Encrypt)
                        {
                            FileCrypto.Encrypt(input, output, encryptionKeyProvider(), cancel, onProgress);
                            if (options.DeleteSourceOnSuccess)
                            {
                                // 元ファイルを消す前に、書いたファイルが正しく戻せるものかを MAC で照合しておく
                                output.Flush(true);
                                output.Position = 0;
                                FileCrypto.Verify(output, keyProvider, cancel);
                            }
                        }
                        else
                        {
                            FileCrypto.Decrypt(input, output, keyProvider, cancel, onProgress);
                        }
                        output.Flush(true);
                    }
                }

                result.OutputPath = MoveToUniqueName(tempPath, directory, outputName, GetKeepSuffix(options.Mode, outputName));
                result.Kind = ResultKind.Success;
            }
            catch (OperationCanceledException)
            {
                result.Kind = ResultKind.Canceled;
                result.Message = "キャンセルしました";
            }
            catch (CryptoFileException ex)
            {
                result.Kind = ResultKind.Failed;
                result.Message = ex.Message;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException
                || ex is System.Security.Cryptography.CryptographicException)
            {
                result.Kind = ResultKind.Failed;
                result.Message = ex.Message;
            }
            finally
            {
                if (result.Kind != ResultKind.Success)
                {
                    TryDelete(tempPath);
                }
            }

            if (result.Kind == ResultKind.Success && options.DeleteSourceOnSuccess)
            {
                try
                {
                    File.Delete(sourcePath);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    result.Message = "元ファイルは削除できませんでした: " + ex.Message;
                }
            }
            return result;
        }

        // 一時ファイルを空いている名前に変える。File.Move は移動先があると失敗する(上書きしない)ので、
        // 名前を決めてから移すまでの間に同名ファイルができても、次の番号で取り直す
        private static string MoveToUniqueName(string tempPath, string directory, string outputName, string keepSuffix)
        {
            for (int attempt = 0; ; attempt++)
            {
                string outputPath = MakeUniquePath(directory, outputName, keepSuffix, PathExists);
                try
                {
                    File.Move(tempPath, outputPath);
                    return outputPath;
                }
                catch (IOException) when (attempt < 10 && PathExists(outputPath))
                {
                }
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }
    }
}
