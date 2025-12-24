using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using System;
using System.IO;
using System.Threading.Tasks;

namespace ChanoPhotoBooth.Services
{
    public class AwsS3Service
    {
        private readonly IAmazonS3 _s3Client;
        private readonly string _bucketName;
        private readonly string _region;

        public AwsS3Service(string accessKey, string secretKey, string bucketName, string region)
        {
            _bucketName = bucketName;
            _region = region;
            _s3Client = new AmazonS3Client(accessKey, secretKey, RegionEndpoint.GetBySystemName(region));
        }

        public async Task<string> UploadImageAndGetPreSignedUrlAsync(string localFilePath, string sessionId)
        {
            // Generate unique key
            var key = $"sessions/{DateTime.UtcNow:yyyyMMdd}/session-{sessionId}-{Guid.NewGuid()}.jpg";

            // Upload file
            var putRequest = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = key,
                FilePath = localFilePath,
                ContentType = "image/jpeg",
                CannedACL = S3CannedACL.Private // Keep bucket private, use pre-signed URLs
            };

            await _s3Client.PutObjectAsync(putRequest);

            // Generate pre-signed URL (24 hours expiry)
            var preSignedRequest = new GetPreSignedUrlRequest
            {
                BucketName = _bucketName,
                Key = key,
                Verb = HttpVerb.GET,
                Expires = DateTime.UtcNow.AddHours(24)
            };

            var preSignedUrl = _s3Client.GetPreSignedURL(preSignedRequest);
            return preSignedUrl;
        }

        public void Dispose()
        {
            _s3Client?.Dispose();
        }
    }
}

