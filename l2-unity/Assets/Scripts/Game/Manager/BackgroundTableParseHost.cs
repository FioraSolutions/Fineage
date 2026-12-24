using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Reads text table files on the main thread, parses on a worker, publishes on the main thread.
/// Parsing must not touch Unity APIs.
/// </summary>
public static class BackgroundTableParseHost
{
    public static IEnumerator Run<T>(
        IReadOnlyList<string> filePaths,
        Func<IReadOnlyList<string>, T> parseOnWorker,
        Action<T> publishOnMainThread)
    {
        if (parseOnWorker == null)
            throw new ArgumentNullException(nameof(parseOnWorker));
        if (publishOnMainThread == null)
            throw new ArgumentNullException(nameof(publishOnMainThread));

        string[] payloads = ReadPayloads(filePaths);
        T parsed = default;
        Exception failure = null;
        Task worker = Task.Run(() =>
        {
            try
            {
                parsed = parseOnWorker(payloads);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        while (!worker.IsCompleted)
            yield return null;

        if (failure != null)
            throw failure;

        publishOnMainThread(parsed);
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
            payloads[i] = string.IsNullOrEmpty(path) || !File.Exists(path) ? null : File.ReadAllText(path);
        }

        return payloads;
    }
}