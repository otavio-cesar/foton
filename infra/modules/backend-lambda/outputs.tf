output "api_origin" {
  description = "Normalized origin contract consumed by the foundation."
  value = {
    kind        = "lambda"
    domain_name = local.function_url_domain
  }
}

output "function_name" {
  description = "Lambda function name."
  value       = aws_lambda_function.api.function_name
}

output "function_arn" {
  description = "Lambda function ARN."
  value       = aws_lambda_function.api.arn
}

output "function_url" {
  description = "Private Function URL. Requests must be signed or pass through the authorized CloudFront distribution."
  value       = aws_lambda_function_url.api.function_url
}

output "quotes_bucket" {
  description = "Disposable quotes bucket."
  value       = aws_s3_bucket.quotes.bucket
}
