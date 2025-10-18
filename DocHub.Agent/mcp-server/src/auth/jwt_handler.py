"""
JWT authentication handler for DocHub MCP Server
"""

import jwt
from datetime import datetime, timezone
from typing import Dict, Any, Optional
from utils.config import Config
from utils.logger import setup_logger

logger = setup_logger(__name__)

class JWTHandler:
    """Handles JWT token validation and user context extraction"""
    
    def __init__(self, config: Config):
        self.config = config
        self.secret_key = config.JWT_SECRET
        self.issuer = config.JWT_ISSUER
        self.audience = config.JWT_AUDIENCE
    
    def validate_token(self, token: str) -> Dict[str, Any]:
        """
        Validate JWT token and return payload
        
        Args:
            token: JWT token string
            
        Returns:
            Dict containing token payload
            
        Raises:
            jwt.InvalidTokenError: If token is invalid
        """
        try:
            # Remove 'Bearer ' prefix if present
            if token.startswith('Bearer '):
                token = token[7:]
            
            # Decode and validate token
            payload = jwt.decode(
                token,
                self.secret_key,
                algorithms=['HS256'],
                issuer=self.issuer,
                audience=self.audience,
                options={
                    'verify_exp': True,
                    'verify_iat': True,
                    'verify_iss': True,
                    'verify_aud': True
                }
            )
            
            logger.info(f"Token validated for user: {payload.get('email', 'unknown')}")
            return payload
            
        except jwt.ExpiredSignatureError:
            logger.warning("Token has expired")
            raise jwt.InvalidTokenError("Token has expired")
        except jwt.InvalidTokenError as e:
            logger.warning(f"Invalid token: {str(e)}")
            raise
    
    def get_user_id(self, token: str) -> str:
        """Extract user ID from token"""
        payload = self.validate_token(token)
        return payload.get('sub') or payload.get('nameid', '')
    
    def get_user_email(self, token: str) -> str:
        """Extract user email from token"""
        payload = self.validate_token(token)
        return payload.get('email', '')
    
    def get_user_roles(self, token: str) -> list:
        """Extract user roles from token"""
        payload = self.validate_token(token)
        return payload.get('role', [])
    
    def is_token_valid(self, token: str) -> bool:
        """Check if token is valid without raising exception"""
        try:
            self.validate_token(token)
            return True
        except jwt.InvalidTokenError:
            return False
    
    def get_auth_headers(self, token: str) -> Dict[str, str]:
        """Get authorization headers for API requests"""
        return {
            'Authorization': f'Bearer {token}',
            'Content-Type': 'application/json'
        }

