# The static frontend is persistent infrastructure. These declarations move its
# ownership out of this historical runtime state without deleting live resources.
removed {
  from = aws_s3_bucket.frontend

  lifecycle {
    destroy = false
  }
}

removed {
  from = aws_s3_bucket_public_access_block.frontend

  lifecycle {
    destroy = false
  }
}

removed {
  from = aws_s3_bucket_server_side_encryption_configuration.frontend

  lifecycle {
    destroy = false
  }
}

removed {
  from = aws_s3_bucket_versioning.frontend

  lifecycle {
    destroy = false
  }
}

removed {
  from = aws_s3_bucket_policy.frontend

  lifecycle {
    destroy = false
  }
}
