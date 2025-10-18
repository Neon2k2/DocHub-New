"""
Content Parser - Reads file contents and extracts employee information for mapping
"""

import os
import re
import logging
from typing import Dict, Any, List, Optional, Tuple
from pathlib import Path
from utils.logger import setup_logger

logger = setup_logger(__name__)

class ContentParser:
    """Parses file contents to extract employee information for mapping"""
    
    def __init__(self):
        self.fuzzy_threshold = 90  # Fuzzy matching threshold
        self.ocr_enabled = True
        self.ocr_language = 'eng'
        
        # Common employee field patterns
        self.employee_patterns = {
            'email': [
                r'\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z|a-z]{2,}\b',
                r'email[:\s]*([A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z|a-z]{2,})',
                r'mail[:\s]*([A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z|a-z]{2,})'
            ],
            'employee_id': [
                r'employee[_\s]*id[:\s]*([A-Za-z0-9_-]+)',
                r'emp[_\s]*id[:\s]*([A-Za-z0-9_-]+)',
                r'id[:\s]*([A-Za-z0-9_-]+)',
                r'staff[_\s]*id[:\s]*([A-Za-z0-9_-]+)'
            ],
            'full_name': [
                r'name[:\s]*([A-Za-z\s]+)',
                r'employee[:\s]*([A-Za-z\s]+)',
                r'staff[:\s]*([A-Za-z\s]+)',
                r'([A-Z][a-z]+\s+[A-Z][a-z]+)',  # First Last pattern
                r'([A-Z][a-z]+\s+[A-Z][a-z]+\s+[A-Z][a-z]+)'  # First Middle Last
            ],
            'first_name': [
                r'first[_\s]*name[:\s]*([A-Za-z]+)',
                r'given[_\s]*name[:\s]*([A-Za-z]+)'
            ],
            'last_name': [
                r'last[_\s]*name[:\s]*([A-Za-z]+)',
                r'surname[:\s]*([A-Za-z]+)',
                r'family[_\s]*name[:\s]*([A-Za-z]+)'
            ]
        }
    
    async def parse_excel_content(self, file_path: str) -> List[Dict[str, Any]]:
        """Parse Excel file and extract employee data"""
        
        try:
            import pandas as pd
            
            # Read Excel file
            df = pd.read_excel(file_path)
            
            # Convert to list of dictionaries
            employees = []
            for _, row in df.iterrows():
                employee = {}
                for col in df.columns:
                    # Normalize column names
                    col_lower = col.lower().strip()
                    value = str(row[col]) if pd.notna(row[col]) else ""
                    
                    # Map common column names
                    if any(pattern in col_lower for pattern in ['email', 'mail']):
                        employee['email'] = value
                    elif any(pattern in col_lower for pattern in ['employee_id', 'emp_id', 'staff_id', 'id']):
                        employee['employee_id'] = value
                    elif any(pattern in col_lower for pattern in ['full_name', 'name', 'employee_name']):
                        employee['full_name'] = value
                    elif any(pattern in col_lower for pattern in ['first_name', 'given_name', 'fname']):
                        employee['first_name'] = value
                    elif any(pattern in col_lower for pattern in ['last_name', 'surname', 'family_name', 'lname']):
                        employee['last_name'] = value
                    else:
                        # Keep original column name
                        employee[col] = value
                
                # Normalize full name if not present
                if 'full_name' not in employee and 'first_name' in employee and 'last_name' in employee:
                    employee['full_name'] = f"{employee['first_name']} {employee['last_name']}"
                
                employees.append(employee)
            
            logger.info(f"Parsed {len(employees)} employees from Excel file")
            return employees
            
        except Exception as e:
            logger.error(f"Error parsing Excel file: {str(e)}")
            return []
    
    async def parse_pdf_content(self, file_path: str) -> Dict[str, Any]:
        """Parse PDF file and extract employee information"""
        
        try:
            # Try pypdf first (faster)
            try:
                import pypdf
                with open(file_path, 'rb') as file:
                    pdf_reader = pypdf.PdfReader(file)
                    text = ""
                    for page in pdf_reader.pages:
                        text += page.extract_text() + "\n"
            except:
                # Fallback to pdfminer
                from pdfminer.high_level import extract_text
                text = extract_text(file_path)
            
            # Extract employee information
            employee_info = self._extract_employee_info_from_text(text)
            employee_info['file_type'] = 'pdf'
            employee_info['file_path'] = file_path
            
            return employee_info
            
        except Exception as e:
            logger.error(f"Error parsing PDF file {file_path}: {str(e)}")
            return {'file_type': 'pdf', 'file_path': file_path, 'error': str(e)}
    
    async def parse_docx_content(self, file_path: str) -> Dict[str, Any]:
        """Parse DOCX file and extract employee information"""
        
        try:
            from docx import Document
            
            doc = Document(file_path)
            text = ""
            
            # Extract text from paragraphs
            for paragraph in doc.paragraphs:
                text += paragraph.text + "\n"
            
            # Extract text from tables
            for table in doc.tables:
                for row in table.rows:
                    for cell in row.cells:
                        text += cell.text + " "
                    text += "\n"
            
            # Extract employee information
            employee_info = self._extract_employee_info_from_text(text)
            employee_info['file_type'] = 'docx'
            employee_info['file_path'] = file_path
            
            return employee_info
            
        except Exception as e:
            logger.error(f"Error parsing DOCX file {file_path}: {str(e)}")
            return {'file_type': 'docx', 'file_path': file_path, 'error': str(e)}
    
    async def parse_image_content(self, file_path: str) -> Dict[str, Any]:
        """Parse image file using OCR and extract employee information"""
        
        if not self.ocr_enabled:
            return {'file_type': 'image', 'file_path': file_path, 'error': 'OCR disabled'}
        
        try:
            import pytesseract
            from PIL import Image
            
            # Open image
            image = Image.open(file_path)
            
            # Extract text using OCR
            text = pytesseract.image_to_string(image, lang=self.ocr_language)
            
            # Extract employee information
            employee_info = self._extract_employee_info_from_text(text)
            employee_info['file_type'] = 'image'
            employee_info['file_path'] = file_path
            employee_info['ocr_confidence'] = 'medium'  # Could be enhanced with confidence scores
            
            return employee_info
            
        except Exception as e:
            logger.error(f"Error parsing image file {file_path}: {str(e)}")
            return {'file_type': 'image', 'file_path': file_path, 'error': str(e)}
    
    def _extract_employee_info_from_text(self, text: str) -> Dict[str, Any]:
        """Extract employee information from text using regex patterns"""
        
        employee_info = {}
        text_lower = text.lower()
        
        # Extract email
        for pattern in self.employee_patterns['email']:
            matches = re.findall(pattern, text, re.IGNORECASE)
            if matches:
                employee_info['email'] = matches[0]
                break
        
        # Extract employee ID
        for pattern in self.employee_patterns['employee_id']:
            matches = re.findall(pattern, text_lower)
            if matches:
                employee_info['employee_id'] = matches[0]
                break
        
        # Extract full name
        for pattern in self.employee_patterns['full_name']:
            matches = re.findall(pattern, text, re.IGNORECASE)
            if matches:
                # Clean up the name
                name = matches[0].strip()
                if len(name) > 2 and not any(char.isdigit() for char in name):
                    employee_info['full_name'] = name
                    break
        
        # Extract first and last names separately
        for pattern in self.employee_patterns['first_name']:
            matches = re.findall(pattern, text_lower)
            if matches:
                employee_info['first_name'] = matches[0].strip()
                break
        
        for pattern in self.employee_patterns['last_name']:
            matches = re.findall(pattern, text_lower)
            if matches:
                employee_info['last_name'] = matches[0].strip()
                break
        
        return employee_info
    
    async def parse_file_content(self, file_path: str) -> Dict[str, Any]:
        """Parse any supported file type and extract employee information"""
        
        file_path = Path(file_path)
        
        if not file_path.exists():
            return {'error': f'File not found: {file_path}'}
        
        file_extension = file_path.suffix.lower()
        
        if file_extension in ['.xlsx', '.xls']:
            # Excel files are handled separately
            return {'file_type': 'excel', 'file_path': str(file_path)}
        elif file_extension == '.pdf':
            return await self.parse_pdf_content(str(file_path))
        elif file_extension == '.docx':
            return await self.parse_docx_content(str(file_path))
        elif file_extension in ['.jpg', '.jpeg', '.png', '.bmp', '.tiff']:
            return await self.parse_image_content(str(file_path))
        else:
            return {'error': f'Unsupported file type: {file_extension}'}
    
    def normalize_name(self, name: str) -> str:
        """Normalize name for matching (remove punctuation, lowercase, etc.)"""
        
        if not name:
            return ""
        
        # Remove punctuation and extra spaces
        normalized = re.sub(r'[^\w\s]', '', name.lower())
        normalized = re.sub(r'\s+', ' ', normalized).strip()
        
        return normalized
    
    def fuzzy_match_names(self, name1: str, name2: str) -> bool:
        """Check if two names match using fuzzy matching"""
        
        try:
            from rapidfuzz import fuzz
            
            normalized1 = self.normalize_name(name1)
            normalized2 = self.normalize_name(name2)
            
            if not normalized1 or not normalized2:
                return False
            
            # Calculate similarity ratio
            ratio = fuzz.ratio(normalized1, normalized2)
            
            return ratio >= self.fuzzy_threshold
            
        except ImportError:
            # Fallback to simple matching
            return self.normalize_name(name1) == self.normalize_name(name2)
    
    async def map_files_to_employees(self, employee_data: List[Dict[str, Any]], file_paths: List[str]) -> Dict[str, List[str]]:
        """Map files to employees based on content analysis"""
        
        mapping = {}
        
        # Parse all files
        file_contents = {}
        for file_path in file_paths:
            content = await self.parse_file_content(file_path)
            file_contents[file_path] = content
        
        # Map each employee to their files
        for employee in employee_data:
            employee_key = self._get_employee_key(employee)
            matching_files = []
            
            for file_path, content in file_contents.items():
                if self._file_matches_employee(content, employee):
                    matching_files.append(file_path)
            
            if matching_files:
                mapping[employee_key] = matching_files
        
        return mapping
    
    def _get_employee_key(self, employee: Dict[str, Any]) -> str:
        """Get a unique key for the employee"""
        
        if 'email' in employee and employee['email']:
            return employee['email']
        elif 'employee_id' in employee and employee['employee_id']:
            return employee['employee_id']
        elif 'full_name' in employee and employee['full_name']:
            return employee['full_name']
        else:
            return f"employee_{hash(str(employee))}"
    
    def _file_matches_employee(self, file_content: Dict[str, Any], employee: Dict[str, Any]) -> bool:
        """Check if a file matches an employee based on content"""
        
        if 'error' in file_content:
            return False
        
        # Check email match
        if 'email' in file_content and 'email' in employee:
            if file_content['email'].lower() == employee['email'].lower():
                return True
        
        # Check employee ID match
        if 'employee_id' in file_content and 'employee_id' in employee:
            if file_content['employee_id'].lower() == employee['employee_id'].lower():
                return True
        
        # Check name match
        if 'full_name' in file_content and 'full_name' in employee:
            if self.fuzzy_match_names(file_content['full_name'], employee['full_name']):
                return True
        
        # Check first/last name match
        if ('first_name' in file_content and 'last_name' in file_content and 
            'first_name' in employee and 'last_name' in employee):
            if (self.fuzzy_match_names(file_content['first_name'], employee['first_name']) and
                self.fuzzy_match_names(file_content['last_name'], employee['last_name'])):
                return True
        
        return False
    
    async def parse_excel_content(self, file_path: str) -> List[Dict[str, Any]]:
        """Parse Excel file and return employee data"""
        
        try:
            df = pd.read_excel(file_path)
            employees = []
            
            # Try to identify key columns
            email_col = next((col for col in df.columns if 'email' in col.lower()), None)
            name_col = next((col for col in df.columns if 'name' in col.lower()), None)
            id_col = next((col for col in df.columns if 'id' in col.lower()), None)
            
            for index, row in df.iterrows():
                employee_data = {}
                if email_col:
                    employee_data['email'] = str(row[email_col]) if pd.notna(row[email_col]) else None
                if name_col:
                    employee_data['full_name'] = str(row[name_col]) if pd.notna(row[name_col]) else None
                if id_col:
                    employee_data['employee_id'] = str(row[id_col]) if pd.notna(row[id_col]) else None
                
                # Add all other columns as generic data
                for col in df.columns:
                    if col not in [email_col, name_col, id_col]:
                        employee_data[col.lower().replace(' ', '_')] = str(row[col]) if pd.notna(row[col]) else None
                
                employees.append(employee_data)
            
            return employees
            
        except Exception as e:
            logger.error(f"Error parsing Excel file {file_path}: {e}")
            return []
