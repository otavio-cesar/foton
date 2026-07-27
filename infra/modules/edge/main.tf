locals {
  root_domain = try(var.custom_domain_names[0], "")
  route53_zone_id = (
    var.manage_route53_zone
    ? try(aws_route53_zone.frontend[0].zone_id, "")
    : var.existing_route53_zone_id
  )

  api_target_origin_id = var.api_mode == "active" ? var.api_origin_id : var.frontend_origin_id

  # AWS-managed policies. AllViewerExceptHostHeader is intended for Lambda
  # function URL and API Gateway origins and preserves reserved viewer headers
  # such as x-amz-content-sha256 without forwarding the public Host value.
  api_cache_policy_id          = "4135ea2d-6df8-44a3-9df3-4b5a84be39ad"
  api_origin_request_policy_id = "b689b0a8-53d0-40ab-baf2-68738e2966ac"
}

resource "aws_cloudfront_origin_access_control" "frontend" {
  name                              = "${var.resource_name_prefix}-frontend"
  description                       = "CloudFront access to the private frontend bucket"
  origin_access_control_origin_type = "s3"
  signing_behavior                  = "always"
  signing_protocol                  = "sigv4"
}

resource "aws_cloudfront_origin_access_control" "api_lambda" {
  name                              = "${var.resource_name_prefix}-api-lambda"
  description                       = "CloudFront access to a private Lambda function URL"
  origin_access_control_origin_type = "lambda"
  signing_behavior                  = "always"
  signing_protocol                  = "sigv4"
}

resource "aws_cloudfront_function" "api_maintenance" {
  name    = "${var.resource_name_prefix}-api-maintenance"
  runtime = "cloudfront-js-2.0"
  comment = "Canonicalizes the public host and returns API maintenance responses when required"
  publish = true
  code    = <<-EOT
    function queryString(query) {
      var parts = [];

      for (var name in query) {
        var values = query[name].multiValue || [query[name]];

        for (var index = 0; index < values.length; index++) {
          var value = values[index].value;
          parts.push(encodeURIComponent(name) + (value ? "=" + encodeURIComponent(value) : ""));
        }
      }

      return parts.length ? "?" + parts.join("&") : "";
    }

    function handler(event) {
      var request = event.request;
      var canonicalHost = ${jsonencode(local.root_domain)};
      var requestHost = request.headers.host ? request.headers.host.value : "";

      if (canonicalHost && requestHost && requestHost !== canonicalHost) {
        return {
          statusCode: 301,
          statusDescription: "Moved Permanently",
          headers: {
            "cache-control": { value: "public, max-age=3600" },
            "location": {
              value: "https://" + canonicalHost + request.uri + queryString(request.querystring)
            }
          }
        };
      }

      var maintenance = ${jsonencode(var.api_mode == "maintenance")};
      var apiPath = request.uri === "/health" || request.uri.indexOf("/api/") === 0;

      if (!maintenance || !apiPath) {
        return request;
      }

      var allowedOrigins = ${jsonencode(var.allowed_origins)};
      var requestedOrigin = request.headers.origin ? request.headers.origin.value : "";
      var responseOrigin = allowedOrigins.indexOf(requestedOrigin) >= 0 ? requestedOrigin : (allowedOrigins[0] || "*");
      var body = JSON.stringify({
        status: 503,
        title: "API temporarily unavailable",
        detail: "The API is undergoing planned maintenance."
      });

      return {
        statusCode: 503,
        statusDescription: "Service Unavailable",
        headers: {
          "access-control-allow-headers": { value: "Content-Type,Idempotency-Key,X-Amz-Content-Sha256" },
          "access-control-allow-methods": { value: "GET,HEAD,OPTIONS,POST" },
          "access-control-allow-origin": { value: responseOrigin },
          "cache-control": { value: "no-store, max-age=0" },
          "content-type": { value: "application/problem+json; charset=utf-8" },
          "retry-after": { value: "${tostring(var.maintenance_retry_after_seconds)}" }
        },
        body: body
      };
    }
  EOT
}

resource "aws_acm_certificate" "frontend" {
  provider = aws.us_east_1
  count    = length(var.custom_domain_names) > 0 ? 1 : 0

  domain_name               = var.custom_domain_names[0]
  subject_alternative_names = slice(var.custom_domain_names, 1, length(var.custom_domain_names))
  validation_method         = "DNS"

  tags = var.tags

  lifecycle {
    create_before_destroy = true
    prevent_destroy       = true
  }
}

resource "aws_route53_zone" "frontend" {
  count = var.manage_route53_zone && local.root_domain != "" ? 1 : 0

  name = local.root_domain

  tags = merge(var.tags, {
    Name = local.root_domain
  })

  lifecycle {
    prevent_destroy = true
  }
}

resource "aws_route53_record" "frontend_certificate_validation" {
  for_each = local.route53_zone_id != "" && length(aws_acm_certificate.frontend) > 0 ? {
    for option in aws_acm_certificate.frontend[0].domain_validation_options : option.domain_name => {
      name  = option.resource_record_name
      type  = option.resource_record_type
      value = option.resource_record_value
    }
  } : {}

  allow_overwrite = true
  name            = each.value.name
  records         = [each.value.value]
  ttl             = 300
  type            = each.value.type
  zone_id         = local.route53_zone_id
}

resource "aws_acm_certificate_validation" "frontend" {
  provider = aws.us_east_1
  count    = var.enable_custom_domain ? 1 : 0

  certificate_arn         = aws_acm_certificate.frontend[0].arn
  validation_record_fqdns = [for record in aws_route53_record.frontend_certificate_validation : record.fqdn]
}

resource "aws_cloudfront_distribution" "frontend" {
  enabled             = true
  is_ipv6_enabled     = true
  default_root_object = "index.html"
  price_class         = var.price_class
  aliases             = var.enable_custom_domain ? var.custom_domain_names : []

  origin {
    domain_name              = var.frontend_bucket_domain_name
    origin_id                = var.frontend_origin_id
    origin_access_control_id = aws_cloudfront_origin_access_control.frontend.id
  }

  dynamic "origin" {
    for_each = var.api_origin == null ? [] : [var.api_origin]
    iterator = api

    content {
      domain_name = api.value.domain_name
      origin_id   = var.api_origin_id

      origin_access_control_id = api.value.kind == "lambda" ? aws_cloudfront_origin_access_control.api_lambda.id : null

      custom_origin_config {
        http_port              = 80
        https_port             = 443
        origin_protocol_policy = api.value.kind == "lambda" ? "https-only" : "http-only"
        origin_ssl_protocols   = ["TLSv1.2"]
      }
    }
  }

  default_cache_behavior {
    target_origin_id       = var.frontend_origin_id
    viewer_protocol_policy = "redirect-to-https"
    allowed_methods        = ["GET", "HEAD", "OPTIONS"]
    cached_methods         = ["GET", "HEAD"]
    compress               = true

    forwarded_values {
      query_string = false

      cookies {
        forward = "none"
      }
    }

    function_association {
      event_type   = "viewer-request"
      function_arn = aws_cloudfront_function.api_maintenance.arn
    }
  }

  ordered_cache_behavior {
    path_pattern             = "/api/*"
    target_origin_id         = local.api_target_origin_id
    viewer_protocol_policy   = "redirect-to-https"
    allowed_methods          = ["DELETE", "GET", "HEAD", "OPTIONS", "PATCH", "POST", "PUT"]
    cached_methods           = ["GET", "HEAD"]
    compress                 = true
    cache_policy_id          = local.api_cache_policy_id
    origin_request_policy_id = local.api_origin_request_policy_id

    function_association {
      event_type   = "viewer-request"
      function_arn = aws_cloudfront_function.api_maintenance.arn
    }
  }

  ordered_cache_behavior {
    path_pattern             = "/health"
    target_origin_id         = local.api_target_origin_id
    viewer_protocol_policy   = "redirect-to-https"
    allowed_methods          = ["GET", "HEAD", "OPTIONS"]
    cached_methods           = ["GET", "HEAD"]
    compress                 = true
    cache_policy_id          = local.api_cache_policy_id
    origin_request_policy_id = local.api_origin_request_policy_id

    function_association {
      event_type   = "viewer-request"
      function_arn = aws_cloudfront_function.api_maintenance.arn
    }
  }

  restrictions {
    geo_restriction {
      restriction_type = "none"
    }
  }

  viewer_certificate {
    acm_certificate_arn            = var.enable_custom_domain ? aws_acm_certificate_validation.frontend[0].certificate_arn : null
    cloudfront_default_certificate = var.enable_custom_domain ? false : true
    minimum_protocol_version       = var.enable_custom_domain ? "TLSv1.2_2021" : null
    ssl_support_method             = var.enable_custom_domain ? "sni-only" : null
  }

  tags = var.tags

  lifecycle {
    prevent_destroy = true

    precondition {
      condition     = var.api_mode == "maintenance" || var.api_origin != null
      error_message = "api_origin is required when api_mode is active."
    }

    precondition {
      condition     = !var.enable_custom_domain || (length(var.custom_domain_names) > 0 && local.route53_zone_id != "")
      error_message = "A custom domain requires at least one domain name and a managed or existing Route 53 zone."
    }
  }
}

resource "aws_route53_record" "frontend_alias_a" {
  for_each = var.enable_custom_domain ? toset(var.custom_domain_names) : toset([])

  name    = each.value
  type    = "A"
  zone_id = local.route53_zone_id

  alias {
    evaluate_target_health = false
    name                   = aws_cloudfront_distribution.frontend.domain_name
    zone_id                = aws_cloudfront_distribution.frontend.hosted_zone_id
  }
}

resource "aws_route53_record" "frontend_alias_aaaa" {
  for_each = var.enable_custom_domain ? toset(var.custom_domain_names) : toset([])

  name    = each.value
  type    = "AAAA"
  zone_id = local.route53_zone_id

  alias {
    evaluate_target_health = false
    name                   = aws_cloudfront_distribution.frontend.domain_name
    zone_id                = aws_cloudfront_distribution.frontend.hosted_zone_id
  }
}
