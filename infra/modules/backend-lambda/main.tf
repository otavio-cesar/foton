locals {
  function_name        = var.function_name != "" ? var.function_name : "${var.resource_name_prefix}-api"
  quotes_bucket_prefix = var.quotes_bucket_prefix != "" ? var.quotes_bucket_prefix : "${var.resource_name_prefix}-quotes-"
  function_url_domain  = split("/", replace(aws_lambda_function_url.api.function_url, "https://", ""))[0]
  source_code_hash = (
    var.lambda_source_code_hash != null
    ? var.lambda_source_code_hash
    : filebase64sha256(var.lambda_package_path)
  )
}

data "aws_partition" "current" {}

data "aws_caller_identity" "current" {}

data "aws_region" "current" {}

locals {
  gmail_smtp_secret_arn_pattern = join("", [
    "arn:",
    data.aws_partition.current.partition,
    ":secretsmanager:",
    data.aws_region.current.region,
    ":",
    data.aws_caller_identity.current.account_id,
    ":secret:",
    var.gmail_smtp_secret_name,
    "-*"
  ])
}

data "aws_iam_policy_document" "lambda_assume_role" {
  statement {
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_s3_bucket" "quotes" {
  bucket        = var.quotes_bucket_name != "" ? var.quotes_bucket_name : null
  bucket_prefix = var.quotes_bucket_name == "" ? local.quotes_bucket_prefix : null
  force_destroy = var.quotes_bucket_force_destroy

  tags = merge(var.tags, {
    Name = "${var.resource_name_prefix}-quotes"
  })
}

resource "aws_s3_bucket_public_access_block" "quotes" {
  bucket = aws_s3_bucket.quotes.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_server_side_encryption_configuration" "quotes" {
  bucket = aws_s3_bucket.quotes.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_s3_bucket_versioning" "quotes" {
  bucket = aws_s3_bucket.quotes.id

  versioning_configuration {
    status = "Enabled"
  }
}

resource "aws_iam_role" "api" {
  name               = "${var.resource_name_prefix}-lambda"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = var.tags
}

resource "aws_iam_role_policy_attachment" "basic_execution" {
  role       = aws_iam_role.api.name
  policy_arn = "arn:${data.aws_partition.current.partition}:iam::aws:policy/service-role/AWSLambdaBasicExecutionRole"
}

data "aws_iam_policy_document" "quotes" {
  statement {
    actions = [
      "s3:GetObject",
      "s3:PutObject"
    ]

    resources = ["${aws_s3_bucket.quotes.arn}/${var.quotes_prefix}*"]
  }

  statement {
    actions   = ["s3:ListBucket"]
    resources = [aws_s3_bucket.quotes.arn]

    condition {
      test     = "StringLike"
      variable = "s3:prefix"
      values   = ["${var.quotes_prefix}*"]
    }
  }
}

resource "aws_iam_role_policy" "quotes" {
  name   = "${var.resource_name_prefix}-quotes-s3"
  role   = aws_iam_role.api.id
  policy = data.aws_iam_policy_document.quotes.json
}

data "aws_iam_policy_document" "gmail_smtp" {
  count = trimspace(var.gmail_smtp_secret_name) == "" ? 0 : 1

  statement {
    actions   = ["secretsmanager:GetSecretValue"]
    resources = [local.gmail_smtp_secret_arn_pattern]
  }
}

resource "aws_iam_role_policy" "gmail_smtp" {
  count = trimspace(var.gmail_smtp_secret_name) == "" ? 0 : 1

  name   = "${var.resource_name_prefix}-gmail-smtp-secret"
  role   = aws_iam_role.api.id
  policy = data.aws_iam_policy_document.gmail_smtp[0].json
}

resource "aws_cloudwatch_log_group" "api" {
  name              = "/aws/lambda/${local.function_name}"
  retention_in_days = var.log_retention_days

  tags = var.tags
}

resource "aws_lambda_function" "api" {
  function_name = local.function_name
  role          = aws_iam_role.api.arn
  handler       = var.lambda_handler
  runtime       = var.lambda_runtime

  filename         = var.lambda_package_path
  source_code_hash = local.source_code_hash

  architectures                  = var.architectures
  memory_size                    = var.memory_size
  timeout                        = var.timeout_seconds
  reserved_concurrent_executions = var.reserved_concurrent_executions

  environment {
    variables = merge(
      var.environment_variables,
      trimspace(var.gmail_smtp_secret_name) == "" ? {} : {
        GMAIL_SMTP_SECRET_ID = var.gmail_smtp_secret_name
      },
      {
        CORS_ALLOWED_ORIGINS = join(",", var.allowed_origins)
        QUOTES_BUCKET_NAME   = aws_s3_bucket.quotes.bucket
        QUOTES_PREFIX        = var.quotes_prefix
      }
    )
  }

  depends_on = [
    aws_cloudwatch_log_group.api,
    aws_iam_role_policy.gmail_smtp,
    aws_iam_role_policy.quotes,
    aws_iam_role_policy_attachment.basic_execution
  ]

  tags = var.tags
}

resource "aws_lambda_function_url" "api" {
  function_name      = aws_lambda_function.api.function_name
  authorization_type = "AWS_IAM"
}

resource "aws_lambda_permission" "cloudfront_function_url" {
  statement_id           = "AllowCloudFrontFunctionUrl"
  action                 = "lambda:InvokeFunctionUrl"
  function_name          = aws_lambda_function.api.function_name
  principal              = "cloudfront.amazonaws.com"
  source_arn             = var.cloudfront_distribution_arn
  function_url_auth_type = "AWS_IAM"
}

resource "aws_lambda_permission" "cloudfront_invoke_function" {
  statement_id             = "AllowCloudFrontInvokeFunction"
  action                   = "lambda:InvokeFunction"
  function_name            = aws_lambda_function.api.function_name
  principal                = "cloudfront.amazonaws.com"
  source_arn               = var.cloudfront_distribution_arn
  invoked_via_function_url = true
}
