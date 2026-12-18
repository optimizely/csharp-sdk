/*
 * Copyright 2025, 2026, Optimizely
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

namespace OptimizelySDK.Cmab
{
    internal static class CmabConstants
    {
        public const string DEFAULT_PREDICTION_URL_TEMPLATE = "https://prediction.cmab.optimizely.com/predict/{0}";
        public const string EU_PREDICTION_URL_TEMPLATE = "https://eu.prediction.cmab.optimizely.com/predict/{0}";
        public const string DEFAULT_REGION = "US";
        public const string EU_REGION = "EU";
        public const int DEFAULT_CACHE_SIZE = 10_000;
        public const string CONTENT_TYPE = "application/json";

        public const string ERROR_FETCH_FAILED_FMT = "CMAB decision fetch failed with status: {0}";
        public const string ERROR_INVALID_RESPONSE = "Invalid CMAB fetch response";
        public const string EXHAUST_RETRY_MESSAGE = "Exhausted all retries for CMAB request";

        public const string USER_NOT_IN_CMAB_EXPERIMENT =
            "User [{0}] not in CMAB experiment [{1}] due to traffic allocation.";

        public const string CMAB_FETCH_FAILED =
            "Failed to fetch CMAB data for experiment {0}.";

        public const string CMAB_UNSUPPORTED_REGION =
            "CMAB experiment \"{0}\" is not supported in region \"{1}\". Skipping CMAB decision.";

        public static readonly TimeSpan MAX_TIMEOUT = TimeSpan.FromSeconds(10);
        public static readonly TimeSpan DEFAULT_CACHE_TTL = TimeSpan.FromMinutes(30);

        public const int CMAB_MAX_RETRIES = 1;
        public static readonly TimeSpan CMAB_INITIAL_BACKOFF = TimeSpan.FromMilliseconds(100);

        private static readonly Dictionary<string, string> PREDICTION_URL_TEMPLATES_BY_REGION =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { DEFAULT_REGION, DEFAULT_PREDICTION_URL_TEMPLATE },
                { EU_REGION, EU_PREDICTION_URL_TEMPLATE },
            };

        public static string GetPredictionUrlTemplate(string region)
        {
            if (string.IsNullOrEmpty(region))
            {
                return null;
            }

            return PREDICTION_URL_TEMPLATES_BY_REGION.TryGetValue(region, out var template)
                ? template
                : null;
        }

        public static bool IsSupportedRegion(string region)
        {
            return string.IsNullOrEmpty(region) ||
                   PREDICTION_URL_TEMPLATES_BY_REGION.ContainsKey(region);
        }
    }
}
