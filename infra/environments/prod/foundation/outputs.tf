output "frontend_bucket" {
  description = "Persistent frontend bucket."
  value       = module.static_site.bucket_id
}

output "frontend_bucket_domain_name" {
  description = "Frontend S3 origin domain."
  value       = module.static_site.bucket_domain_name
}

output "cloudfront_distribution_id" {
  description = "Persistent CloudFront distribution ID."
  value       = module.edge.cloudfront_distribution_id
}

output "cloudfront_distribution_arn" {
  description = "Persistent CloudFront distribution ARN passed to the Lambda runtime."
  value       = module.edge.cloudfront_distribution_arn
}

output "cloudfront_url" {
  description = "Public CloudFront URL."
  value       = module.edge.cloudfront_url
}

output "api_mode" {
  description = "Current edge API mode."
  value       = module.edge.api_mode
}

output "route53_zone_id" {
  description = "Route 53 zone ID."
  value       = module.edge.route53_zone_id
}

output "route53_name_servers" {
  description = "Managed Route 53 name servers."
  value       = module.edge.route53_name_servers
}

output "acm_certificate_arn" {
  description = "CloudFront certificate ARN."
  value       = module.edge.acm_certificate_arn
}
