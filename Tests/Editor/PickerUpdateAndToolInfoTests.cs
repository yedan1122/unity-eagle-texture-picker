using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Yedan.EagleTexturePicker.Tests
{
    public sealed class PickerUpdateAndToolInfoTests
    {
        private const string ReleaseBase =
            "https://github.com/yedan1122/unity-eagle-texture-picker/releases/";
        private static readonly DateTime NowUtc =
            new DateTime(2026, 12, 21, 5, 0, 0, DateTimeKind.Utc);

        private static string Release(
            string tag, bool draft = false, bool prerelease = false, bool withAssets = true,
            bool withChecksum = true, string digest = "sha256:abc123")
        {
            string version = tag.StartsWith("v", StringComparison.Ordinal) ? tag.Substring(1) : tag;
            string assets = withAssets
                ? "{\"name\":\"EagleTextureBridge-" + version + ".tgz\"," +
                  "\"browser_download_url\":\"" + ReleaseBase + "download/" + tag +
                  "/EagleTextureBridge-" + version + ".tgz\",\"size\":385136," +
                  "\"digest\":\"" + digest + "\"}," +
                  (withChecksum
                      ? "{\"name\":\"SHA256SUMS.txt\",\"browser_download_url\":\"" + ReleaseBase +
                        "download/" + tag + "/SHA256SUMS.txt\",\"size\":95}"
                      : string.Empty)
                : string.Empty;
            if (assets.EndsWith(",", StringComparison.Ordinal))
                assets = assets.Substring(0, assets.Length - 1);
            return "{\"tag_name\":\"" + tag + "\",\"name\":\"Release " + tag +
                   "\",\"draft\":" + (draft ? "true" : "false") +
                   ",\"prerelease\":" + (prerelease ? "true" : "false") +
                   ",\"html_url\":\"" + ReleaseBase + "tag/" + tag +
                   "\",\"published_at\":\"2026-12-21T00:00:00Z\",\"body\":\"Notes\"," +
                   "\"assets\":[" + assets + "]}";
        }

        private static string ReleasesJson(params string[] releases)
        {
            return "[" + string.Join(",", releases) + "]";
        }

        [Test]
        public void SemanticVersion_ComparesNumbersNotStrings()
        {
            PickerSemanticVersion current;
            PickerSemanticVersion higher;
            PickerSemanticVersion lower;
            Assert.IsTrue(PickerSemanticVersion.TryParse("v0.6.1", out current));
            Assert.IsTrue(PickerSemanticVersion.TryParse("0.10.0", out higher));
            Assert.IsTrue(PickerSemanticVersion.TryParse("0.6.1-beta.2", out lower));
            Assert.AreEqual(0, current.CompareTo(current));
            Assert.Greater(higher.CompareTo(current), 0);
            Assert.Less(lower.CompareTo(current), 0);
            Assert.AreEqual("0.6.1", current.ToString());
            Assert.IsTrue(lower.IsPrerelease);
            Assert.IsFalse(current.IsPrerelease);
        }

        [Test]
        public void SemanticVersion_RejectsMalformedVersions()
        {
            PickerSemanticVersion ignored;
            Assert.IsFalse(PickerSemanticVersion.TryParse(string.Empty, out ignored));
            Assert.IsFalse(PickerSemanticVersion.TryParse("0.6", out ignored));
            Assert.IsFalse(PickerSemanticVersion.TryParse("0.6.01", out ignored));
            Assert.IsFalse(PickerSemanticVersion.TryParse("0.6.1.2", out ignored));
            Assert.IsFalse(PickerSemanticVersion.TryParse("0.6.x", out ignored));
            Assert.IsFalse(PickerSemanticVersion.TryParse("0.6.1-", out ignored));
        }

        [Test]
        public void Evaluator_PicksHighestStablePublishedReleaseWithInstallAssets()
        {
            string json = ReleasesJson(
                Release("v0.9.0", draft: true),
                Release("v0.8.0", prerelease: true),
                Release("v0.7.0", withAssets: false),
                Release("v0.6.2"),
                Release("v0.6.0"));
            PickerUpdateCheckResult result =
                PickerUpdateEvaluator.Evaluate("0.6.1", json, NowUtc);
            Assert.AreEqual(PickerUpdateState.Available, result.state);
            Assert.AreEqual("0.6.2", result.latest.version);
            Assert.AreEqual("v0.6.2", result.latest.tagName);
            StringAssert.Contains("发现新版本 v0.6.2", result.message);
            StringAssert.Contains("EagleTextureBridge-0.6.2.tgz", result.latest.packageDownloadUrl);
            Assert.AreEqual(385136L, result.latest.packageSize);
            Assert.AreEqual(NowUtc, result.checkedUtc);
            Assert.AreEqual("0.6.1", result.currentVersion);
        }

        [Test]
        public void Evaluator_EqualOrOlderReleaseIsUpToDateAndDraftIsNotNewer()
        {
            string json = ReleasesJson(Release("v0.6.1"), Release("v0.6.0"));
            PickerUpdateCheckResult result =
                PickerUpdateEvaluator.Evaluate("0.6.1", json, NowUtc);
            Assert.AreEqual(PickerUpdateState.UpToDate, result.state);
            Assert.AreEqual("当前已是最新版本 v0.6.1", result.message);
            Assert.AreEqual(PickerUpdateState.UpToDate,
                PickerUpdateEvaluator.Evaluate("0.7.0", ReleasesJson(Release("v0.6.2")), NowUtc).state);
            Assert.AreEqual(PickerUpdateState.UpToDate,
                PickerUpdateEvaluator.Evaluate("0.6.1", ReleasesJson(Release("v0.9.0", draft: true)), NowUtc).state);
            Assert.AreEqual(PickerUpdateState.UpToDate,
                PickerUpdateEvaluator.Evaluate("0.6.1", ReleasesJson(Release("v0.9.0-beta.1", prerelease: true)), NowUtc).state);
        }

        [Test]
        public void Evaluator_RequiresDigestOrChecksumAndValidCurrentVersion()
        {
            Assert.AreEqual(PickerUpdateState.UpToDate,
                PickerUpdateEvaluator.Evaluate("0.6.1",
                    ReleasesJson(Release("v0.6.2", withChecksum: false, digest: string.Empty)), NowUtc).state);
            PickerUpdateCheckResult invalidJson =
                PickerUpdateEvaluator.Evaluate("0.6.1", "{\"not\":\"an array\"}", NowUtc);
            Assert.AreEqual(PickerUpdateState.Failed, invalidJson.state);
            Assert.AreEqual("invalid-response", invalidJson.errorCode);
            Assert.IsFalse(invalidJson.message.Contains("已是最新"));
            PickerUpdateCheckResult invalidCurrent =
                PickerUpdateEvaluator.Evaluate("unknown", "[]", NowUtc);
            Assert.AreEqual(PickerUpdateState.Failed, invalidCurrent.state);
            Assert.AreEqual("current-version", invalidCurrent.errorCode);
        }

        [Test]
        public void Evaluator_RejectsNonGitHubLinksFromReleaseResponse()
        {
            string json = ReleasesJson(
                Release("v0.6.2").Replace(ReleaseBase, "https://evil.example/"));
            PickerUpdateCheckResult result =
                PickerUpdateEvaluator.Evaluate("0.6.1", json, NowUtc);
            Assert.AreEqual(PickerUpdateState.UpToDate, result.state);
        }

        [Test]
        public void CacheFreshness_IsTwentyFourHourWindowNotWallClockDate()
        {
            var result = new PickerUpdateCheckResult { checkedUtc = NowUtc };
            Assert.IsTrue(PickerUpdateCache.IsFresh(result, NowUtc.AddHours(23.99)));
            Assert.IsFalse(PickerUpdateCache.IsFresh(result, NowUtc.AddHours(24)));
            Assert.IsFalse(PickerUpdateCache.IsFresh(result, NowUtc.AddMinutes(-1)));
            Assert.IsFalse(PickerUpdateCache.IsFresh(new PickerUpdateCheckResult(), NowUtc));
        }

        [Test]
        public void SourceLabels_AreHumanReadableForEveryKnownPackageSource()
        {
            Assert.AreEqual("UPM 本地压缩包", PickerToolFacts.SourceLabelFor("LocalTarball"));
            Assert.AreEqual("UPM 本地文件夹", PickerToolFacts.SourceLabelFor("Local"));
            Assert.AreEqual("项目内嵌包", PickerToolFacts.SourceLabelFor("Embedded"));
            Assert.AreEqual("Git 仓库", PickerToolFacts.SourceLabelFor("Git"));
            Assert.AreEqual("UPM 包注册表", PickerToolFacts.SourceLabelFor("Registry"));
            Assert.AreEqual("未识别", PickerToolFacts.SourceLabelFor("SomethingNew"));
        }

        [Test]
        public void DiagnosticReport_HasSafeFactsAndNeverClaimsUpToDateAfterFailure()
        {
            var info = new PickerInstalledToolInfo
            {
                version = "0.6.1",
                sourceCode = "LocalTarball",
                sourceLabel = "UPM 本地压缩包"
            };
            PickerUpdateCheckResult failed = PickerUpdateCheckResult.Failed(
                "暂时无法检查更新，请稍后重试。", "http-404", NowUtc);
            failed.currentVersion = "0.6.1";
            string text = PickerDiagnosticReport.Build(
                info, failed, "2022.3.62f2c1", "Windows 10");
            StringAssert.Contains("版本：v0.6.1", text);
            StringAssert.Contains("Unity：2022.3.62f2c1", text);
            StringAssert.Contains("安装来源：UPM 本地压缩包", text);
            StringAssert.Contains("暂时无法检查更新", text);
            StringAssert.Contains("最近错误代码：http-404", text);
            Assert.IsFalse(text.Contains("已是最新"));
            Assert.IsFalse(text.Contains("C:\\"));
            Assert.IsFalse(text.Contains("Assets/"));
            Assert.IsFalse(text.Contains("EagleLibrary"));
            Assert.IsFalse(text.ToLowerInvariant().Contains("token"));
        }

        [Test]
        public async Task Service_HttpFailureIsFailedNotUpToDateAndUsesNoAuthorization()
        {
            var handler = new StubHandler(HttpStatusCode.NotFound, "{\"message\":\"Not Found\"}");
            using (var client = new HttpClient(handler))
            {
                var service = new PickerUpdateService(
                    client, "https://example.invalid/releases", () => NowUtc);
                PickerUpdateCheckResult result = await service.CheckAsync("0.6.1");
                Assert.AreEqual(PickerUpdateState.Failed, result.state);
                Assert.AreEqual("http-404", result.errorCode);
                Assert.AreEqual("0.6.1", result.currentVersion);
                Assert.IsFalse(result.message.Contains("已是最新"));
                StringAssert.Contains("EagleTextureBridge/0.6.1", handler.UserAgent);
                Assert.IsTrue(string.IsNullOrEmpty(handler.Authorization));
            }
        }

        [Test]
        public async Task Service_ValidReleaseJsonReturnsAvailableWithDownloadLinks()
        {
            var handler = new StubHandler(HttpStatusCode.OK,
                ReleasesJson(Release("v0.6.2")));
            using (var client = new HttpClient(handler))
            {
                var service = new PickerUpdateService(
                    client, "https://example.invalid/releases", () => NowUtc);
                PickerUpdateCheckResult result = await service.CheckAsync("0.6.1");
                Assert.AreEqual(PickerUpdateState.Available, result.state);
                Assert.AreEqual("0.6.2", result.latest.version);
                Assert.IsFalse(string.IsNullOrEmpty(result.latest.packageDownloadUrl));
            }
        }

        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _status;
            private readonly string _body;
            public string UserAgent = string.Empty;
            public string Authorization = string.Empty;

            public StubHandler(HttpStatusCode status, string body)
            {
                _status = status;
                _body = body;
            }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request, CancellationToken cancellationToken)
            {
                UserAgent = request.Headers.UserAgent.ToString();
                Authorization = request.Headers.Authorization != null
                    ? request.Headers.Authorization.ToString() : string.Empty;
                var response = new HttpResponseMessage(_status)
                {
                    Content = new StringContent(_body ?? string.Empty)
                };
                return Task.FromResult(response);
            }
        }
    }
}
