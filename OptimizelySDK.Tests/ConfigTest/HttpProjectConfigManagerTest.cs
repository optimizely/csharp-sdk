/*
 * Copyright 2019-2021, 2023, Optimizely
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 * http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Moq;
using NUnit.Framework;
using OptimizelySDK.Config;
using OptimizelySDK.Logger;
using OptimizelySDK.Tests.NotificationTests;
using OptimizelySDK.Tests.Utils;

namespace OptimizelySDK.Tests.DatafileManagement_Tests
{
    [TestFixture]
    public class HttpProjectConfigManagerTest
    {
        private Mock<ILogger> LoggerMock;
        private Mock<HttpProjectConfigManager.HttpClient> HttpClientMock;

        private Mock<TestNotificationCallbacks> NotificationCallbackMock =
            new Mock<TestNotificationCallbacks>();

        private const string ExpectedRfc1123DateTime = "Thu, 03 Nov 2022 16:00:00 GMT";

        private readonly DateTime _pastLastModified =
            new DateTimeOffset(new DateTime(2022, 11, 3, 16, 0, 0, DateTimeKind.Utc)).UtcDateTime;

        [SetUp]
        public void Setup()
        {
            LoggerMock = new Mock<ILogger>();
            HttpClientMock = new Mock<HttpProjectConfigManager.HttpClient>();
            HttpClientMock.Reset();
            TestHttpProjectConfigManagerUtil.SetClientFieldValue(HttpClientMock.Object);
            LoggerMock.Setup(l => l.Log(It.IsAny<LogLevel>(), It.IsAny<string>()));
            NotificationCallbackMock.Setup(nc => nc.TestConfigUpdateCallback());
        }

        [Test]
        public void TestHttpConfigManagerRetrieveProjectConfigByURL()
        {
            var t = MockSendAsync(TestData.Datafile);
            var httpManager = new HttpProjectConfigManager.Builder()
                .WithUrl("https://cdn.optimizely.com/datafiles/QBw9gFM8oTn7ogY9ANCC1z.json")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(500))
                .WithStartByDefault()
                .Build();

            // This method waits until SendAsync is not triggered.
            // Time is given here to avoid hanging-up in any worst case.
            t.Wait(1000);

            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.RequestUri.ToString() ==
                    "https://cdn.optimizely.com/datafiles/QBw9gFM8oTn7ogY9ANCC1z.json"
                )));
            httpManager.Dispose();
        }

        [Test]
        public void TestHttpConfigManagerWithInvalidStatus()
        {
            MockSendAsync(statusCode: HttpStatusCode.Forbidden);

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithUrl("https://cdn.optimizely.com/datafiles/QBw9gFM8oTn7ogY9ANCC1z.json")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(500))
                .WithStartByDefault()
                .Build();

            LoggerMock.Verify(
                _ => _.Log(LogLevel.ERROR,
                    $"Error fetching datafile \"{HttpStatusCode.Forbidden}\""), Times.AtLeastOnce);

            httpManager.Dispose();
        }

        [Test]
        public void TestSettingIfModifiedSinceInRequestHeader()
        {
            var t = MockSendAsync(
                datafile: string.Empty,
                statusCode: HttpStatusCode.NotModified,
                responseContentHeaders: new Dictionary<string, string>
                {
                    { "Last-Modified", _pastLastModified.ToString("r") },
                }
            );

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(2000))
                .WithStartByDefault()
                .Build(defer: true);
            httpManager.LastModifiedSince = _pastLastModified.ToString("r");
            t.Wait(3000);

            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.Headers.IfModifiedSince.HasValue &&
                    requestMessage.Headers.IfModifiedSince.Value.UtcDateTime.ToString("r") ==
                    ExpectedRfc1123DateTime
                )), Times.Once);
            LoggerMock.Verify(
                _ => _.Log(LogLevel.DEBUG,
                    $"Set If-Modified-Since in request header: {ExpectedRfc1123DateTime}"),
                Times.AtLeastOnce);

            httpManager.Dispose();
        }

        [Test]
        public void TestSettingLastModifiedFromResponseHeader()
        {
            MockSendAsync(
                datafile: TestData.Datafile,
                statusCode: HttpStatusCode.OK,
                responseContentHeaders: new Dictionary<string, string>
                {
                    { "Last-Modified", _pastLastModified.ToString("r") },
                }
            );
            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(500))
                .WithStartByDefault()
                .Build();

            LoggerMock.Verify(
                _ => _.Log(LogLevel.DEBUG,
                    $"Set LastModifiedSince from response header: {ExpectedRfc1123DateTime}"),
                Times.AtLeastOnce);

            httpManager.Dispose();
        }

        [Test]
        public void TestHttpClientHandler()
        {
            var httpConfigHandler = HttpProjectConfigManager.HttpClient.GetHttpClientHandler();
            Assert.IsTrue(httpConfigHandler.AutomaticDecompression ==
                          (DecompressionMethods.Deflate | DecompressionMethods.GZip));
        }

        [Test]
        public void TestHttpConfigManagerRetrieveProjectConfigGivenEmptyFormatUseDefaultFormat()
        {
            var t = MockSendAsync(TestData.Datafile);

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithFormat("")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(500))
                .WithStartByDefault()
                .Build();

            // This "Wait" notifies When SendAsync is triggered.
            // Time is given here to avoid hanging-up in any worst case.
            t.Wait(1000);
            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.RequestUri.ToString() ==
                    "https://cdn.optimizely.com/datafiles/QBw9gFM8oTn7ogY9ANCC1z.json"
                )));
            httpManager.Dispose();
        }

        [Test]
        public void TestHttpConfigManagerRetrieveProjectConfigBySDKKey()
        {
            var t = MockSendAsync(TestData.Datafile);

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(500))
                .WithStartByDefault()
                .Build();

            t.Wait(1000);
            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.RequestUri.ToString() ==
                    "https://cdn.optimizely.com/datafiles/QBw9gFM8oTn7ogY9ANCC1z.json"
                )));
            Assert.IsNotNull(httpManager.GetConfig());
            httpManager.Dispose();
        }

        [Test]
        public void TestHttpConfigManagerEscapesSdkKeyInDatafileUrl()
        {
            var t = MockSendAsync(TestData.Datafile);

            var httpManager = new HttpProjectConfigManager.Builder().WithSdkKey("key?x=1#frag")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(500))
                .WithStartByDefault()
                .Build(true);

            t.Wait(1000);
            // "?" and "#" in the key must stay part of the path, not start a query or a fragment.
            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.RequestUri.Host == "cdn.optimizely.com" &&
                    requestMessage.RequestUri.Query == "" &&
                    requestMessage.RequestUri.Fragment == ""
                )));
            httpManager.Dispose();
        }

        [Test]
        public void TestHttpConfigManagerRetrieveProjectConfigByFormat()
        {
            var t = MockSendAsync(TestData.Datafile);

            var httpManager = new HttpProjectConfigManager.Builder().WithSdkKey("10192104166")
                .WithFormat("https://cdn.optimizely.com/json/{0}.json")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(500))
                .WithStartByDefault()
                .Build(true);

            t.Wait(1000);
            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.RequestUri.ToString() ==
                    "https://cdn.optimizely.com/json/10192104166.json"
                )));

            Assert.IsNotNull(httpManager.GetConfig());

            LoggerMock.Verify(_ => _.Log(LogLevel.DEBUG,
                "Making datafile request to url \"https://cdn.optimizely.com/json/10192104166.json\""));
            httpManager.Dispose();
        }

        [Test]
        public void TestHttpProjectConfigManagerDoesntRaiseExceptionForDefaultErrorHandler()
        {
            var t = MockSendAsync(TestData.Datafile);

            var httpManager = new HttpProjectConfigManager.Builder().WithSdkKey("10192104166")
                .WithFormat("https://cdn.optimizely.com/json/{0}.json")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(500))
                .WithStartByDefault()
                .Build(true);

            t.Wait(1000);
            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.RequestUri.ToString() ==
                    "https://cdn.optimizely.com/json/10192104166.json"
                )));
            var datafileConfig = httpManager.GetConfig();
            Assert.IsNotNull(datafileConfig);
            Assert.IsNull(datafileConfig.GetExperimentFromKey("project_config_not_valid").Key);
            LoggerMock.Verify(_ => _.Log(LogLevel.DEBUG,
                "Making datafile request to url \"https://cdn.optimizely.com/json/10192104166.json\""));
            httpManager.Dispose();
        }

        [Test]
        public void TestOnReadyPromiseResolvedImmediatelyWhenDatafileIsProvided()
        {
            // Revision - 42
            var t = MockSendAsync(TestData.SimpleABExperimentsDatafile,
                TimeSpan.FromMilliseconds(100));

            var httpManager = new HttpProjectConfigManager.Builder()
                // Revision - 15
                .WithSdkKey("10192104166")
                .WithDatafile(TestData.Datafile)
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(500))
                .WithStartByDefault()
                .Build();

            // OnReady waits until is resolved, need to add time in case of deadlock.
            httpManager.OnReady().Wait(10000);

            Assert.AreEqual("15", httpManager.GetConfig().Revision);

            // loaded datafile from config manager after a second.
            // This wait triggers when SendAsync is triggered, OnReadyPromise is already resolved because of hardcoded datafile.
            t.Wait();
            Task.Delay(200).Wait();
            Assert.AreEqual("42", httpManager.GetConfig().Revision);
            httpManager.Dispose();
        }

        [Test]
        public void TestOnReadyPromiseWaitsForProjectConfigRetrievalWhenDatafileIsNotProvided()
        {
            // Revision - 42
            var t = MockSendAsync(TestData.SimpleABExperimentsDatafile,
                TimeSpan.FromMilliseconds(1000));

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromSeconds(2))
                .WithBlockingTimeoutPeriod(TimeSpan.FromSeconds(1))
                .WithStartByDefault(true)
                .Build();
            t.Wait();

            // OnReady waits until is resolved, need to add time in case of deadlock.
            httpManager.OnReady().Wait(10000);
            Assert.NotNull(httpManager.GetConfig());
            httpManager.Dispose();
        }

        [Test]
        public void TestHttpConfigManagerDoesNotWaitForTheConfigWhenDeferIsTrue()
        {
            var t = MockSendAsync(TestData.Datafile, TimeSpan.FromMilliseconds(150));

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromSeconds(2))
                // negligible timeout
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(50))
                .WithStartByDefault()
                .Build(false);

            // When blocking timeout is 0 and defer is false and getconfig immediately called
            // should return null
            Assert.IsNull(httpManager.GetConfig());
            // wait until config is retrieved.
            t.Wait();
            // in case deadlock, it will release after 3sec.
            httpManager.OnReady().Wait(8000);

            HttpClientMock.Verify(_ => _.SendAsync(It.IsAny<HttpRequestMessage>()));
            Assert.NotNull(httpManager.GetConfig());

            httpManager.Dispose();
        }

        #region Notification

        [Test]
        public void TestHttpConfigManagerSendConfigUpdateNotificationWhenProjectConfigGetsUpdated()
        {
            MockSendAsync(TestData.Datafile);

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(1000))
                .WithStartByDefault(false)
                .Build(true);

            httpManager.NotifyOnProjectConfigUpdate +=
                NotificationCallbackMock.Object.TestConfigUpdateCallback;
            httpManager.Start();

            Assert.NotNull(httpManager.GetConfig());
            Task.Delay(200).Wait();
            NotificationCallbackMock.Verify(nc => nc.TestConfigUpdateCallback(), Times.AtLeastOnce);
            httpManager.Dispose();
        }

        [Test]
        public void TestHttpConfigManagerDoesNotSendConfigUpdateNotificationWhenDatafileIsProvided()
        {
            MockSendAsync(TestData.Datafile, TimeSpan.FromMilliseconds(100));

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithDatafile(TestData.Datafile)
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(500))
                .Build();


            httpManager.NotifyOnProjectConfigUpdate +=
                NotificationCallbackMock.Object.TestConfigUpdateCallback;

            NotificationCallbackMock.Verify(nc => nc.TestConfigUpdateCallback(), Times.Never);
            Assert.NotNull(httpManager.GetConfig());
            Assert.NotNull(httpManager.GetConfig());
            httpManager.Dispose();
        }

        [Test]
        public void TestDefaultBlockingTimeoutWhileProvidingZero()
        {
            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithDatafile(TestData.Datafile)
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(1000))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(0))
                .WithStartByDefault(true)
                .Build(true);

            var fieldInfo = httpManager.GetType()
                .GetField("BlockingTimeout",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);
            var expectedBlockingTimeout = (TimeSpan)fieldInfo.GetValue(httpManager);
            Assert.AreNotEqual(expectedBlockingTimeout.TotalSeconds, TimeSpan.Zero.TotalSeconds);

            LoggerMock.Verify(l => l.Log(LogLevel.DEBUG,
                $"Blocking timeout is not valid, using default blocking timeout {TimeSpan.FromSeconds(15).TotalMilliseconds}ms"));
            httpManager.Dispose();
        }

        [Test]
        public void TestDefaultPeriodWhileProvidingZero()
        {
            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithDatafile(TestData.Datafile)
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(0))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(1000))
                .WithStartByDefault(true)
                .Build(true);

            var fieldInfo = typeof(PollingProjectConfigManager).GetField("PollingInterval",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var expectedPollingInterval = (TimeSpan)fieldInfo.GetValue(httpManager);
            Assert.AreNotEqual(expectedPollingInterval.TotalSeconds, TimeSpan.Zero.TotalSeconds);

            LoggerMock.Verify(l => l.Log(LogLevel.DEBUG,
                $"Polling interval is not valid for periodic calls, using default period {TimeSpan.FromMinutes(5).TotalMilliseconds}ms"));
            httpManager.Dispose();
        }

        [Test]
        public void TestDefaultPeriodWhileProvidingNegative()
        {
            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithDatafile(TestData.Datafile)
                .WithLogger(LoggerMock.Object)
                .WithPollingInterval(TimeSpan.FromMilliseconds(-1))
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(1000))
                .WithStartByDefault(true)
                .Build(true);

            var fieldInfo = typeof(PollingProjectConfigManager).GetField("PollingInterval",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var expectedPollingInterval = (TimeSpan)fieldInfo.GetValue(httpManager);
            Assert.AreNotEqual(expectedPollingInterval.TotalSeconds, TimeSpan.Zero.TotalSeconds);

            LoggerMock.Verify(l => l.Log(LogLevel.DEBUG,
                $"Polling interval is not valid for periodic calls, using default period {TimeSpan.FromMinutes(5).TotalMilliseconds}ms"));
            httpManager.Dispose();
        }

        [Test]
        public void TestDefaultPeriodWhileNotProvidingValue()
        {
            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithDatafile(TestData.Datafile)
                .WithLogger(LoggerMock.Object)
                .Build(true);

            var fieldInfo = typeof(PollingProjectConfigManager).GetField("PollingInterval",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var expectedPollingInterval = (TimeSpan)fieldInfo.GetValue(httpManager);
            Assert.AreNotEqual(expectedPollingInterval.TotalSeconds, TimeSpan.Zero.TotalSeconds);

            LoggerMock.Verify(l => l.Log(LogLevel.DEBUG,
                $"No polling interval provided, using default period {TimeSpan.FromMinutes(5).TotalMilliseconds}ms"));
            httpManager.Dispose();
        }

        [Test]
        public void TestDefaultBlockingTimeoutWhileNotProvidingValue()
        {
            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithDatafile(TestData.Datafile)
                .WithLogger(LoggerMock.Object)
                .Build(true);

            var fieldInfo = httpManager.GetType()
                .GetField("BlockingTimeout",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);
            var expectedBlockingTimeout = (TimeSpan)fieldInfo.GetValue(httpManager);
            Assert.AreNotEqual(expectedBlockingTimeout.TotalSeconds, TimeSpan.Zero.TotalSeconds);

            LoggerMock.Verify(l => l.Log(LogLevel.DEBUG,
                $"No Blocking timeout provided, using default blocking timeout {TimeSpan.FromSeconds(15).TotalMilliseconds}ms"));
            httpManager.Dispose();
        }

        [Test]
        public void TestDefaultValuesWhenNotProvided()
        {
            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithDatafile(TestData.Datafile)
                .WithLogger(LoggerMock.Object)
                .Build(true);

            LoggerMock.Verify(l => l.Log(LogLevel.DEBUG,
                $"No polling interval provided, using default period {TimeSpan.FromMinutes(5).TotalMilliseconds}ms"));
            LoggerMock.Verify(l => l.Log(LogLevel.DEBUG,
                $"No Blocking timeout provided, using default blocking timeout {TimeSpan.FromSeconds(15).TotalMilliseconds}ms"));
            httpManager.Dispose();
        }

        [Test]
        public void TestAuthUrlWhenTokenProvided()
        {
            var t = MockSendAsync();

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithLogger(LoggerMock.Object)
                .WithAccessToken("datafile1")
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(50))
                .Build(true);

            // it's to wait if SendAsync is not triggered.
            t.Wait(2000);

            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.RequestUri.ToString() ==
                    "https://config.optimizely.com/datafiles/auth/QBw9gFM8oTn7ogY9ANCC1z.json"
                )));
            httpManager.Dispose();
        }

        [Test]
        public void TestDefaultUrlWhenTokenNotProvided()
        {
            var t = MockSendAsync();

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithLogger(LoggerMock.Object)
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(50))
                .Build(true);

            // it's to wait if SendAsync is not triggered.
            t.Wait(2000);
            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.RequestUri.ToString() ==
                    "https://cdn.optimizely.com/datafiles/QBw9gFM8oTn7ogY9ANCC1z.json"
                )));
            httpManager.Dispose();
        }

        [Test]
        public void TestAuthenticationHeaderWhenTokenProvided()
        {
            var t = MockSendAsync();

            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithLogger(LoggerMock.Object)
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(50))
                .WithAccessToken("datafile1")
                .Build(true);

            // it's to wait if SendAsync is not triggered.
            t.Wait(2000);

            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.Headers.Authorization.ToString() == "Bearer datafile1"
                )));
            httpManager.Dispose();
        }

        [Test]
        public void TestFormatUrlHigherPriorityThanDefaultUrl()
        {
            var t = MockSendAsync();
            var httpManager = new HttpProjectConfigManager.Builder()
                .WithSdkKey("QBw9gFM8oTn7ogY9ANCC1z")
                .WithLogger(LoggerMock.Object)
                .WithFormat("http://customformat/{0}.json")
                .WithAccessToken("datafile1")
                .WithBlockingTimeoutPeriod(TimeSpan.FromMilliseconds(50))
                .Build(true);
            // it's to wait if SendAsync is not triggered.
            t.Wait(2000);
            HttpClientMock.Verify(_ => _.SendAsync(
                It.Is<HttpRequestMessage>(requestMessage =>
                    requestMessage.RequestUri.ToString() ==
                    "http://customformat/QBw9gFM8oTn7ogY9ANCC1z.json"
                )));
            httpManager.Dispose();
        }

        private Task MockSendAsync(string datafile = null, TimeSpan? delay = null,
            HttpStatusCode statusCode = HttpStatusCode.OK,
            Dictionary<string, string> responseContentHeaders = null
        )
        {
            return TestHttpProjectConfigManagerUtil.MockSendAsync(HttpClientMock, datafile, delay,
                statusCode, responseContentHeaders);
        }

        #endregion
    }
}
