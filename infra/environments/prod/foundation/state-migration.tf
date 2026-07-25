# Preserve the existing global resources while adopting the module layout.
moved {
  from = aws_cloudfront_origin_access_control.frontend
  to   = module.edge.aws_cloudfront_origin_access_control.frontend
}

moved {
  from = aws_acm_certificate.frontend[0]
  to   = module.edge.aws_acm_certificate.frontend[0]
}

moved {
  from = aws_route53_zone.frontend[0]
  to   = module.edge.aws_route53_zone.frontend[0]
}

moved {
  from = aws_route53_record.frontend_certificate_validation["higgsenergia.com.br"]
  to   = module.edge.aws_route53_record.frontend_certificate_validation["higgsenergia.com.br"]
}

moved {
  from = aws_route53_record.frontend_certificate_validation["www.higgsenergia.com.br"]
  to   = module.edge.aws_route53_record.frontend_certificate_validation["www.higgsenergia.com.br"]
}

moved {
  from = aws_acm_certificate_validation.frontend[0]
  to   = module.edge.aws_acm_certificate_validation.frontend[0]
}

moved {
  from = aws_cloudfront_distribution.frontend
  to   = module.edge.aws_cloudfront_distribution.frontend
}

moved {
  from = aws_route53_record.frontend_alias_a["higgsenergia.com.br"]
  to   = module.edge.aws_route53_record.frontend_alias_a["higgsenergia.com.br"]
}

moved {
  from = aws_route53_record.frontend_alias_a["www.higgsenergia.com.br"]
  to   = module.edge.aws_route53_record.frontend_alias_a["www.higgsenergia.com.br"]
}

moved {
  from = aws_route53_record.frontend_alias_aaaa["higgsenergia.com.br"]
  to   = module.edge.aws_route53_record.frontend_alias_aaaa["higgsenergia.com.br"]
}

moved {
  from = aws_route53_record.frontend_alias_aaaa["www.higgsenergia.com.br"]
  to   = module.edge.aws_route53_record.frontend_alias_aaaa["www.higgsenergia.com.br"]
}

# The frontend lived in the historical runtime state. It is first forgotten
# there with destroy=false, then adopted here under the persistent foundation.
import {
  to = module.static_site.aws_s3_bucket.frontend
  id = var.frontend_bucket_name
}

import {
  to = module.static_site.aws_s3_bucket_public_access_block.frontend
  id = var.frontend_bucket_name
}

import {
  to = module.static_site.aws_s3_bucket_server_side_encryption_configuration.frontend
  id = var.frontend_bucket_name
}

import {
  to = module.static_site.aws_s3_bucket_versioning.frontend
  id = var.frontend_bucket_name
}

import {
  to = aws_s3_bucket_policy.frontend
  id = var.frontend_bucket_name
}
