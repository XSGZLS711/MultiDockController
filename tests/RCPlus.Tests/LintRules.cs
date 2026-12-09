using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace RCPlus.Tests
{
    /// <summary>
    /// 只看源码文字的规则（相当于 lint）。同一类问题上一轮出现了 4 次（严重 2 + 轻微 12），
    /// 写成规则防止再犯；规则的说明也写在 REVIEW.md 里。
    /// </summary>
    [TestFixture]
    public class LintRules
    {
        private static IEnumerable<(string file, string text)> Sources() =>
            Directory.GetFiles(Path.Combine(Repo.Root, "src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => Path.GetFileName(f) != "SafeAccess.cs")
                .Select(f => (Path.GetFileName(f), File.ReadAllText(f)));

        private static int LineOf(string text, int index) => text.Take(index).Count(c => c == '\n') + 1;

        [Test]
        public void L1_静态字段初始化里不直接用AccessTools取私有成员()
        {
            // 在 static readonly 初始化里直接 FieldRefAccess：游戏改名后这个类的静态初始化失败，
            // 之后每次用到这个类都抛 TypeInitializationException（WorkerHatOption 挂在所有复制人开工上）。
            // 要用 SafeAccess.Field / SafeAccess.Method，取不到时返回 null，用的地方判空。
            var rule = new Regex(@"static\s+readonly\s+[A-Za-z_][\w<>\[\]\.,\s\?]*?\s+[A-Za-z_]\w*\s*=\s*AccessTools\s*\.\s*(FieldRefAccess|StaticFieldRefAccess|MethodDelegate)\b");
            var hits = new List<string>();
            foreach (var (file, text) in Sources())
            {
                foreach (Match m in rule.Matches(text))
                {
                    hits.Add($"{file}:{LineOf(text, m.Index)}");
                }
            }
            Assert.That(hits, Is.Empty, "改用 SafeAccess.Field：" + string.Join(", ", hits));
        }

        [Test]
        public void L2_不用Traverse按名字调私有方法()
        {
            // Traverse.Create(x).Method("名字") 找不到方法时什么都不做也不报错（收获不掉种子那次）。
            // 要用 SafeAccess.Method，找不到时会记日志。
            var rule = new Regex(@"Traverse\s*\.\s*Create\([^;]*?\)\s*\.\s*Method\s*\(", RegexOptions.Singleline);
            var hits = new List<string>();
            foreach (var (file, text) in Sources())
            {
                foreach (Match m in rule.Matches(text))
                {
                    hits.Add($"{file}:{LineOf(text, m.Index)}");
                }
            }
            Assert.That(hits, Is.Empty, "改用 SafeAccess.Method：" + string.Join(", ", hits));
        }

        [Test]
        public void L3_大肥鱼改控制器动画只走PlayBuilding和QueueBuilding()
        {
            // 控制器动画在复制人操作时归原版（复制人跟着控制器动画换段）。WhaleGirlView 直接 building.Play / Queue
            // 会在复制人刚接手的那一秒里把控制器动画改掉甚至暂停，复制人就一动不动直到这单结束（3.5.0 审查时游戏里复现）。
            // 所有改动都要走 PlayBuilding / QueueBuilding，它们在有复制人操作时什么都不做。
            string text = File.ReadAllText(Path.Combine(Repo.Root, "src", "WhaleGirlView.cs"));
            var call = new Regex(@"\bbuilding\s*\.\s*(Play|Queue)\s*\(");
            var method = new Regex(@"(?:private|public|internal)\s+[\w<>\[\]]+\s+(\w+)\s*\(");
            var hits = new List<string>();
            foreach (Match m in call.Matches(text))
            {
                Match owner = method.Matches(text.Substring(0, m.Index)).Cast<Match>().LastOrDefault();
                string name = owner != null ? owner.Groups[1].Value : "?";
                if (name != "PlayBuilding" && name != "QueueBuilding")
                {
                    hits.Add($"WhaleGirlView.cs:{LineOf(text, m.Index)} ({name})");
                }
            }
            Assert.That(hits, Is.Empty, "改用 PlayBuilding / QueueBuilding：" + string.Join(", ", hits));
        }
    }
}
