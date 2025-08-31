using Microsoft.Extensions.Configuration;
using Serilog;

namespace WinFormsAppSerilog
{
    public partial class Form1 : Form
    {
        LogQueueManager logQueue = new LogQueueManager();
        // 设定最大行数（根据需求调整，如10000行）
        private const int MaxLineCount = 20_000;
        // 每次超出时删除的行数（避免频繁操作UI）
        private const int LinesToRemoveWhenOver = 1000;
        private Int64 TotalLogCount = 0;

        public Form1()
        {
            InitializeComponent();
        }

        void InitSerilog()
        {
            //日志级别：Serilog 提供了多个日志级别，从低到高依次为：Verbose/Debug/Information/Warning/Error/Fatal
            IConfiguration configuration = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())  // 设置配置文件所在目录（通常是程序运行目录）
                .AddJsonFile("serilog.json",
                    optional: false,  //指示配置文件是否为 “可选” false（默认）：文件不存在时会抛出异常, true：文件不存在时不抛异常，忽略该配置源
                    reloadOnChange: true) //指示文件修改后是否自动重新加载配置 false（默认）：文件修改后不自动刷新
                .Build();

            // 初始化Serilog
            Serilog.Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(configuration)  // 从配置对象读取Serilog设置
                .WriteTo.Queue(logQueue)  // 将日志写入队列
                .CreateLogger();

        }
        /// <summary>
        /// TextBox 删除指定范围的行
        /// </summary>
        /// <param name="textBox">目标 TextBox 控件</param>
        /// <param name="startLineIndex">起始行索引（0 开始，包含此行列）</param>
        /// <param name="endLineIndex">结束行索引（0 开始，包含此行列）</param>
        /// <exception cref="ArgumentOutOfRangeException">行索引越界时抛出</exception>
        private static void DeleteLineRange(TextBox textBox, int startLineIndex, int endLineIndex)
        {
            // 1. 基础校验（TextBox 未初始化或无文本）
            if (textBox == null || string.IsNullOrEmpty(textBox.Text))
                return;

            // 2. 验证行范围有效性（WPF 用 LineCount 获取总行数）
            int totalLines = textBox.Lines.Length;
            if (startLineIndex < 0 || endLineIndex >= totalLines || startLineIndex > endLineIndex)
            {
                throw new ArgumentOutOfRangeException(
                    message: $"行索引范围无效！当前总行数：{totalLines}，请确保 0 ≤ 起始行 ≤ 结束行 < {totalLines}",
                    paramName: startLineIndex > endLineIndex ? nameof(startLineIndex) : nameof(endLineIndex)
                );
            }

            // 3. 计算删除范围的字符索引（关键步骤）
            int endCharIndex = 0;   // 结束行最后一个字符的索引（含换行符）

            // 3.1 计算起始行的起始索引（累加前 startLineIndex 行的长度 + 换行符长度）
            for (int i = startLineIndex; i < endLineIndex; i++)
            {
                string lineText = textBox.Lines[i];
                endCharIndex += lineText.Length + Environment.NewLine.Length;
            }

            // 如果不是最后一行，需要包含结束行的换行符（最后一行没有换行符）
            if (endLineIndex < totalLines - 1)
            {
                endCharIndex += Environment.NewLine.Length;
            }

            // 4. 执行删除（WPF 同样通过 Selection 操作）
            textBox.SelectionStart = 0;
            textBox.SelectionLength = endCharIndex - 2;
            textBox.SelectedText = "";
        }
        private void Form1_Load(object sender, EventArgs e)
        {
            InitSerilog();
            timer1.Enabled = true;
            Serilog.Log.Information("软件启动完成！");
        }
        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            timer1.Enabled = false;
            Serilog.Log.CloseAndFlush(); // 关闭日志并刷新到文件
        }
        private void timer1_Tick(object sender, EventArgs e)
        {
            try
            {
                var logItems = logQueue.DequeueBatch(50);
                TotalLogCount += logItems.Count;

                foreach (var item in logItems)
                {
                   textBox1.AppendText($"[{item.Timestamp.ToLocalTime():yyyy-MM-dd HH:mm:ss.fff}] {item.Level}: {item.Message}" + Environment.NewLine);
                }
                // 检查是否超出最大行数，超出则删除旧内容
                if (textBox1.Lines.Length > MaxLineCount)
                {
                    DeleteLineRange(textBox1, 0, LinesToRemoveWhenOver);
                }

                // 自动滚动到最新内容
                    textBox1.ScrollToCaret();

                label1.Text = $"总日志数: {TotalLogCount}, 显示日志数: {textBox1.Lines.Length}, 当前队列数: {logItems.Count}";
            }
            catch (Exception ex)
            {
                label1.Text = $"发生错误: {ex.Message}";
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            //测试日志输出（验证配置是否生效）
            Serilog.Log.Verbose("Verbose 级别（仅调试窗口可见）");
            Serilog.Log.Debug("Debug 级别（仅调试窗口可见）");
            Serilog.Log.Information("Information 级别（控制台+调试窗口可见）");
            Serilog.Log.Warning("Warning 级别（控制台+调试窗口+文件可见）");
            Serilog.Log.Error(new Exception("测试异常"), "Error 级别（控制台+调试窗口+文件可见）");
            Serilog.Log.Fatal("Fatal 级别（控制台+调试窗口+文件可见）");
        }
    }
}
