resource "aws_s3_bucket" "snapshot" {
  bucket        = var.snapshot_bucket_name != "" ? var.snapshot_bucket_name : null
  bucket_prefix = var.snapshot_bucket_name == "" ? local.snapshot_bucket_prefix : null
  force_destroy = var.snapshot_bucket_force_destroy

  tags = merge(var.tags, {
    Name = "${var.resource_name_prefix}-sqlite"
  })
}

resource "aws_s3_bucket_public_access_block" "snapshot" {
  bucket = aws_s3_bucket.snapshot.id

  block_public_acls       = true
  block_public_policy     = true
  ignore_public_acls      = true
  restrict_public_buckets = true
}

resource "aws_s3_bucket_server_side_encryption_configuration" "snapshot" {
  bucket = aws_s3_bucket.snapshot.id

  rule {
    apply_server_side_encryption_by_default {
      sse_algorithm = "AES256"
    }
  }
}

resource "aws_s3_bucket_versioning" "snapshot" {
  bucket = aws_s3_bucket.snapshot.id

  versioning_configuration {
    status = "Enabled"
  }
}
