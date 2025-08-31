using Serilog;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;


namespace WinFormsAppSerilog;

/// <summary>
/// 封装Serilog日志事件的对象类
/// </summary>
public class LogItem
{
    /// <summary>
    /// 日志时间戳（UTC时间）
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// 日志级别（Verbose/Debug/Information/Warning/Error/Fatal）
    /// </summary>
    public LogEventLevel Level { get; set; }

    /// <summary>
    /// 日志消息（已渲染的文本）
    /// </summary>
    public string Message { get; set; }

    /// <summary>
    /// 日志消息模板（原始模板，如"User {UserId} logged in"）
    /// </summary>
    public string MessageTemplate { get; set; }

    /// <summary>
    /// 异常信息（若有）
    /// </summary>
    public Exception Exception { get; set; }

    /// <summary>
    /// 日志属性（如上下文信息、自定义属性等）
    /// </summary>
    public object Properties { get; set; }

    /// <summary>
    /// 从Serilog的LogEvent转换为LogItem对象
    /// </summary>
    /// <param name="logEvent">Serilog日志事件</param>
    /// <returns>封装后的日志对象</returns>
    public static LogItem FromLogEvent(LogEvent logEvent)
    {
        return new LogItem
        {
            Timestamp = logEvent.Timestamp.UtcDateTime,
            Level = logEvent.Level,
            Message = logEvent.RenderMessage(), // 渲染消息模板为实际文本
            MessageTemplate = logEvent.MessageTemplate.Text,
            Exception = logEvent.Exception,
            Properties = logEvent.Properties.ToDictionary(
                p => p.Key,
                p => p.Value.ToString() // 将属性值转换为字符串（可根据需求扩展）
            )
        };
    }
}
/// <summary>
/// 日志队列管理器，用于存储和管理LogItem对象
/// </summary>
public class LogQueueManager
{
    // 线程安全的队列，用于存储日志对象
    private readonly ConcurrentQueue<LogItem> _logQueue = new ConcurrentQueue<LogItem>();

    /// <summary>
    /// 队列中当前日志数量
    /// </summary>
    public int Count => _logQueue.Count;

    /// <summary>
    /// 将日志对象加入队列
    /// </summary>
    /// <param name="logItem">日志对象</param>
    public void Enqueue(LogItem logItem)
    {
        if (logItem != null)
        {
            _logQueue.Enqueue(logItem);
        }
    }

    /// <summary>
    /// 从队列中取出一个日志对象（出队）
    /// </summary>
    /// <param name="logItem">取出的日志对象</param>
    /// <returns>是否成功取出（队列非空则成功）</returns>
    public bool TryDequeue(out LogItem logItem)
    {
        return _logQueue.TryDequeue(out logItem);
    }

    /// <summary>
    /// 批量取出队列中的日志对象（出队）
    /// </summary>
    /// <param name="maxCount">最大取出数量</param>
    /// <returns>取出的日志对象列表</returns>
    public List<LogItem> DequeueBatch(int maxCount)
    {
        var batch = new List<LogItem>();
        for (int i = 0; i < maxCount; i++)
        {
            if (_logQueue.TryDequeue(out var item))
            {
                batch.Add(item);
            }
            else
            {
                break; // 队列已空，停止取数
            }
        }
        return batch;
    }

    /// <summary>
    /// 清空队列
    /// </summary>
    public void Clear()
    {
        while (_logQueue.TryDequeue(out _)) { }
    }
}

/// <summary>
/// Serilog自定义Sink，将日志事件输出到LogQueueManager队列
/// </summary>
public class QueueLogSink : ILogEventSink
{
    private readonly LogQueueManager _logQueue;

    /// <summary>
    /// 初始化Sink，关联日志队列
    /// </summary>
    /// <param name="logQueue">日志队列管理器</param>
    public QueueLogSink(LogQueueManager logQueue)
    {
        _logQueue = logQueue;
    }

    /// <summary>
    /// 处理Serilog输出的日志事件，转换后写入队列
    /// </summary>
    /// <param name="logEvent">Serilog日志事件</param>
    public void Emit(LogEvent logEvent)
    {
        // 将LogEvent转换为LogItem并加入队列
        var logItem = LogItem.FromLogEvent(logEvent);
        _logQueue.Enqueue(logItem);
    }
}
public static class QueueLogSinkExtensions
{
    /// <summary>
    /// 向Serilog添加队列Sink
    /// </summary>
    /// <param name="sinkConfiguration">Serilog Sink配置</param>
    /// <param name="logQueue">日志队列管理器</param>
    /// <returns>配置对象（链式调用）</returns>
    public static LoggerConfiguration Queue(
        this LoggerSinkConfiguration sinkConfiguration,
        LogQueueManager logQueue)
    {
        return sinkConfiguration.Sink(new QueueLogSink(logQueue));
    }
}