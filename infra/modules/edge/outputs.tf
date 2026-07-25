output "cloudfront_distribution_id" {
  description = "CloudFront distribution ID."
  value       = aws_cloudfront_distribution.frontend.id
}

output "cloudfront_distribution_arn" {
  description = "CloudFront distribution ARN."
  value       = aws_cloudfront_distribution.frontend.arn
}

output "cloudfront_url" {
  description = "CloudFront URL."
  value       = "https://${aws_cloudfront_distribution.frontend.domain_name}"
}

output "frontend_oac_id" {
  description = "Frontend S3 origin access control ID."
  value       = aws_cloudfront_origin_access_control.frontend.id
}

output "lambda_oac_id" {
  description = "Lambda Function URL origin access control ID."
  value       = aws_cloudfront_origin_access_control.api_lambda.id
}

output "acm_certificate_arn" {
  description = "ACM certificate ARN, when custom domains are configured."
  value       = try(aws_acm_certificate.frontend[0].arn, null)
}

output "route53_zone_id" {
  description = "Managed or supplied Route 53 zone ID."
  value       = local.route53_zone_id != "" ? local.route53_zone_id : null
}

output "route53_name_servers" {
  description = "Authoritative name servers when the module manages the zone."
  value       = try(aws_route53_zone.frontend[0].name_servers, [])
}

output "api_mode" {
  description = "Current edge API mode."
  value       = var.api_mode
}
