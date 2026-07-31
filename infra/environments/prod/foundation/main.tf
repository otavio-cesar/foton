locals {
  tags = merge(var.additional_tags, {
    Project     = var.project_name
    Environment = var.environment
    ManagedBy   = "terraform"
    Stack       = "foundation"
  })
}

module "static_site" {
  source = "../../../modules/static-site"

  resource_name_prefix = var.resource_name_prefix
  bucket_name          = var.frontend_bucket_name
  bucket_prefix        = var.frontend_bucket_prefix
  force_destroy        = false
  versioning_enabled   = true
  tags                 = local.tags
}

module "edge" {
  source = "../../../modules/edge"

  providers = {
    aws           = aws
    aws.us_east_1 = aws.us_east_1
  }

  resource_name_prefix        = var.resource_name_prefix
  frontend_bucket_domain_name = module.static_site.bucket_domain_name
  frontend_origin_id          = var.frontend_origin_id
  api_origin_id               = var.api_origin_id
  api_mode                    = var.api_mode
  api_origin                  = var.api_origin
  allowed_origins             = var.allowed_origins
  custom_domain_names         = var.custom_domain_names
  enable_custom_domain        = var.enable_custom_domain
  manage_route53_zone         = var.manage_route53_zone
  existing_route53_zone_id    = var.existing_route53_zone_id
  price_class                 = var.price_class
  tags                        = local.tags
}

data "aws_iam_policy_document" "frontend_bucket" {
  statement {
    actions   = ["s3:GetObject"]
    resources = ["${module.static_site.bucket_arn}/*"]

    principals {
      type        = "Service"
      identifiers = ["cloudfront.amazonaws.com"]
    }

    condition {
      test     = "StringEquals"
      variable = "AWS:SourceArn"
      values   = [module.edge.cloudfront_distribution_arn]
    }
  }
}

resource "aws_s3_bucket_policy" "frontend" {
  bucket = module.static_site.bucket_id
  policy = data.aws_iam_policy_document.frontend_bucket.json

  depends_on = [module.static_site]
}

resource "aws_route53_record" "google_site_verification" {
  zone_id = module.edge.route53_zone_id
  name    = var.custom_domain_names[0]
  type    = "TXT"
  ttl     = 300
  records = ["google-site-verification=Y3zDQm_LhdAqWRVm1VdQav0ngZNlLAkopYliZ2SXGW8"]
}
