using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Reads text table files on a worker, parses on a worker, publishes on the main thread.
/// Parsing and file I/O must not touch Unity APIs.
/// </summary>
public static class BackgroundTableParseHost
{
    sealed class WorkerResult<T>
    {
        public T Value;
        public Exception Failure;
    }

    public static IEnumerator Run<T>(
        IReadOnlyList<string> filePaths,
        Func<IReadOnlyList<string>, T> parseOnWorker,
        Action<T> publishOnMainThread)
    {
        if (parseOnWorker == null)
            throw new ArgumentNullException(nameof(parseOnWorker));
        if (publishOnMainThread == null)
            throw new ArgumentNullException(nameof(publishOnMainThread));

        var worker = Task.Run(() =>
        {
            var result = new WorkerResult<T>();
            try
            {
                string[] payloads = ReadPayloads(filePaths);
                result.Value = parseOnWorker(payloads);
            }
            catch (Exception ex)
            {
                result.Failure = ex;
            }

            return result;
        });

        while (!worker.IsCompleted)
            yield return null;

        WorkerResult<T> parsed = worker.GetAwaiter().GetResult();
        if (parsed.Failure != null)
            ExceptionDispatchInfo.Capture(parsed.Failure).Throw();

        publishOnMainThread(parsed.Value);
    }

    public static IEnumerator RunSingleFile<T>(
        string filePath,
        Func<string, T> parseOnWorker,
        Action<T> publishOnMainThread)
    {
        return Run(
            new[] { filePath },
            texts => parseOnWorker(texts.Count > 0 ? texts[0] : null),
            publishOnMainThread);
    }

    static string[] ReadPayloads(IReadOnlyList<string> filePaths)
    {
        if (filePaths == null || filePaths.Count == 0)
            return Array.Empty<string>();

        var payloads = new string[filePaths.Count];
        for (int i = 0; i < filePaths.Count; i++)
        {
            string path = filePaths[i];
            if (string.IsNullOrEmpty(path))
            {
                payloads[i] = null;
                continue;
            }

            if (!File.Exists(path))
                payloads[i] = null;
            else
                payloads[i] = File.ReadAllText(path);
        }

        return payloads;
    }
}