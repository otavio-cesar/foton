output "bucket_id" {
  description = "Frontend bucket name."
  value       = aws_s3_bucket.frontend.id
}

output "bucket_arn" {
  description = "Frontend bucket ARN."
  value       = aws_s3_bucket.frontend.arn
}

output "bucket_domain_name" {
  description = "Regional S3 domain used by CloudFront."
  value       = aws_s3_bucket.frontend.bucket_regional_domain_name
}

output "public_access_block_id" {
  description = "Public access block identifier, useful for explicit binding dependencies."
  value       = aws_s3_bucket_public_access_block.frontend.id
}
